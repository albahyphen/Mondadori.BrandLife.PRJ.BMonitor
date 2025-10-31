using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using System.Web.Script.Serialization;

using CNM = Hyphen.ChalcoNet.Model;
using IDBM = Hyphen.ChalcoNet.IDB.Model;
using JTRM = Hyphen.ChalcoNet.JTR.Model;
using IDBS = Hyphen.ChalcoNet.IDB.Model.Assets.Serialization;
using Hyphen.Extensions.String;
using Hyphen.ChalcoNet.IDB.Datasets;
using NLog;
using Newtonsoft.Json;
using System.Net.Http;
using System.Threading;
using System.Data;

namespace Mondadori.BrandLife.PRJ.BMonitor.Export
{
    public enum EnumApiLinkTypes
    {
        File,
        Thumb,
        Medium,
        Big
    }

    public class Rest
    {
        NLog.Logger logger = NLog.LogManager.GetLogger(typeof(Rest).FullName);

        IDBM.Workgroup workgroup;
        PayLoader payLoader;
        string urlBMonitor;
        Dictionary<string, string> requestDefaultHeaders;

        public Rest(IDBM.Workgroup workgroup, string fullQuery) : this(new PayLoader(workgroup))
        {
            try
            {
                payLoader.Load(fullQuery);
                bool statusOk = SendRequest(payLoader);
                payLoader.SendMail(statusOk);
            }
            catch (Exception exc)
            {
                logger.Error(exc);
            }
        }

        private Rest(PayLoader payLoader)
        {
            this.payLoader = payLoader;
            urlBMonitor = payLoader.Configuration.ContextualizedConfiguration.GetSetting<string>(Properties.Settings.Default.IDB_SETTINGS_BMONITOR_REST_URL);
            if (String.IsNullOrEmpty(urlBMonitor))
            {
                throw new Exception("Invalid BMonitor URL setting: " + Properties.Settings.Default.IDB_SETTINGS_BMONITOR_REST_URL);
            }
            string bmonitorHeaderToken = payLoader.Configuration.ContextualizedConfiguration.GetSetting<string>(Properties.Settings.Default.IDB_SETTINGS_BMONITOR_HEADER_TOKEN);

            requestDefaultHeaders = new Dictionary<string, string>()
            {
                { "token", bmonitorHeaderToken }
            };
        }

        public Rest(IDBM.Workgroup workgroup, bool volumiArchiviati) : this(new PayLoader(workgroup, volumiArchiviati))
        {
            try
            {
                this.workgroup = workgroup;

                int latestDatasetVersion = payLoader.Load(null);

                int jsonPartition = Properties.Settings.Default.JSON_ITEMS_PARTITION;

                if (payLoader.Payloads.Count > 0)
                {
                    if (Properties.Settings.Default.SAVE_PAYLOAD_AS_JSON)
                    {
                        if (jsonPartition > 0)
                        {
                            logger.Trace("Split json by {0} items", jsonPartition);
                            for (int i = 0; i < payLoader.Payloads.Count; i += jsonPartition)
                            {
                                System.IO.File.WriteAllText(System.IO.Path.Combine(Properties.Settings.Default.PAYLOAD_JSON_PATH, String.Format(@"mbmToBMonitor_{0}_{1}.json", DateTime.Now.ToString(Configuration.LONG_DATETIME_FORMAT), i)), JsonConvert.SerializeObject(payLoader.Payloads.Skip(i).Take(jsonPartition)));
                            }
                        }
                        else
                        {
                            string output = JsonConvert.SerializeObject(payLoader.Payloads);
                            System.IO.File.WriteAllText(System.IO.Path.Combine(Properties.Settings.Default.PAYLOAD_JSON_PATH, String.Format(@"mbmToBMonitor_{0}.json", DateTime.Now.ToString(Configuration.LONG_DATETIME_FORMAT))), output);
                        }
                    }

                    bool statusOk = SendRequest(payLoader);

                    if (statusOk)
                    {
                        logger.Info("Send to BMonitor OK");

                        //delete hashes for retry (send to bmonitor error)
                        payLoader.Payloads.Where(p => p.ToRetry).ForEach(p =>
                        {
                            logger.Info("To retry next time " + p.Guid);
                            workgroup.Identity.ChalcoNet.SqlDBManager.ExecuteQuery($"DELETE FROM shr_idb_sync_items WHERE [guid] = '{p.Guid}' AND id_shr_idb_sync = {payLoader.DatasetId}");
                        });

                        //INCREASE VERSION
                        payLoader.Configuration.IncreaseDatasetVersion(latestDatasetVersion + 1);
                        logger.Info("Dataset Version increased: " + (latestDatasetVersion + 1));

                    }
                    else
                    {

                        //DO NOT INCREASE VERSION
                        logger.Error("Dataset Version not increase due send to BMonitor error");
                    }

                    payLoader.SendMail(statusOk);
                }
                else
                {
                    //DO NOT INCREASE VERSION
                    payLoader.Configuration.RollbackDatasetVersion();
                    logger.Info("Nothing to export. Latest Dataset Version: " + payLoader.Configuration.GetCurrentDatasetVersion());
                }
                
                
                //payloads.Clear();
            }
            catch (Exception exc)
            {
                logger.Error(exc);
            }

        }

        public bool SendRequest(PayLoader payLoader)
        {
            bool res = true;

            if(Properties.Settings.Default.SEND_REQUEST)
            {
                int lastOKSendPayload = 0;
                try
                {
                    var serializer = new JavaScriptSerializer();

                    foreach (var payload in payLoader.Payloads)
                    {
                        HttpClient client = new HttpClient();
                        foreach(var header in requestDefaultHeaders)
                        {
                            client.DefaultRequestHeaders.Add(header.Key, header.Value);
                        }
                        
                        var requestPayload = Newtonsoft.Json.JsonConvert.SerializeObject(new List<PayLoad.ElementBook> { payload });
                        var content = new StringContent(requestPayload, Encoding.UTF8, "application/json");
                        logger.Trace("BMonitor Request: {0}", requestPayload);

                        string responseKoMessage = string.Empty;
                        int retryCounter = 0;
                        bool skip = false;
                        while (retryCounter < 3 && !skip)
                        {
                            try
                            {
                                var response = client.PostAsync(urlBMonitor, content);
                                var result = response.Result;
                                var responseString = response.Result.Content.ReadAsStringAsync();

                                logger.Debug(responseString.Result);

                                dynamic responseObj = serializer.Deserialize(responseString.Result, typeof(object));

                                if (result.StatusCode == System.Net.HttpStatusCode.OK)
                                {
                                    if (responseObj["response"]["content"][0]["status"]?.ToString().ToUpper() == "KO")
                                    {
                                        responseKoMessage = responseObj["response"]["content"][0]["message"]?.ToString();
                                        logger.Debug("BMonitor KO message: {0}", responseKoMessage);
                                        
                                        payload.ToRetry = false;
                                    }
                                    else
                                    {
                                        logger.Trace("Tentitve n. {0} OK", retryCounter + 1);
                                        //se status = OK vado a resettare il Ko message, magari popolato da un precedente retry andato in errore
                                        responseKoMessage = String.Empty;
                                    }

                                }
                                else
                                {
                                    logger.Info("Tentative n. {0} Response code: {1}, will retry next run", retryCounter + 1, result.StatusCode);
                                    //qualcosa è andato storto, ci riprovo al prossimo giro, metto to retry in modo da andare a cancellare l'hash relativo all'item corrente
                                    payLoader.Payloads[lastOKSendPayload].KOMessage = "To BMonitor FAIL status: " + (int)result.StatusCode;
                                    payload.ToRetry = true;
                                }
                                //ha dato KO ma è stato comunque processato lato bMonitor, oppure errore != 200 quindi riprovo il giro successivo
                                skip = true;
                            }
                            catch (Exception exc)
                            {
                                logger.Info("Tentative n. {0} Unable to parse BMonitor response... retrying in 1 second. ErrorMessage: {1}", retryCounter + 1, exc);
                                responseKoMessage = "Unable to parse BMonitor response";
                                retryCounter++;
                                Thread.Sleep(1000);
                                client = new HttpClient();
                                foreach (var header in requestDefaultHeaders)
                                {
                                    client.DefaultRequestHeaders.Add(header.Key, header.Value);
                                }
                            }

                            if(retryCounter == 3) 
                            {
                                payload.ToRetry = true;
                            }
                        }
                        
                        payload.KOMessage = responseKoMessage;
                        
                        lastOKSendPayload++;

                    }

                }
                catch (Exception exc)
                {
                    payLoader.Payloads[lastOKSendPayload].KOMessage = "To BMonitor FAIL";

                    for (int index = lastOKSendPayload + 1; index < payLoader.Payloads.Count; index++)
                    {
                        payLoader.Payloads[index].KOMessage = "Not send to BMonitor due previous errors";
                    }

                    logger.Error(exc, "POST to BMonitor Failed");
                    logger.Error(exc);
                    res = false;
                }
            }

            return res;
            
        }


    }

}
