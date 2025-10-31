using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using CNM = Hyphen.ChalcoNet.Model;
using IDBM = Hyphen.ChalcoNet.IDB.Model;
using JTRM = Hyphen.ChalcoNet.JTR.Model;

using Hyphen.Extensions.String;
using Hyphen.Extensions.Collections;

namespace Mondadori.BrandLife.PRJ.BMonitor
{
    internal class Program
    {
        static void Main(string[] args)
        {
            var arguments = args.ParseConsoleApplicationArguments();

            if (arguments.ContainsKey("export"))
            {
                using (CNM.ChalcoNet cn = new CNM.ChalcoNet())
                {
                    CNM.User cnuser = null;
#if !DEBUG
                    cnuser = cn.Login(System.Security.Principal.WindowsIdentity.GetCurrent());
#else
                cnuser = cn.Login(cn.Users.GetByUniqueID(Properties.Settings.Default.DEBUG_USER_UID));
#endif
                    using (IDBM.IDB idb = new IDBM.IDB(cn))
                    {
                        IDBM.Workgroup workgroup = idb.Workgroups.GetByID(Properties.Settings.Default.ID_IDB_WORKGROUP);


                        switch (arguments["export"].ToLower())
                        {
                            case "xml":
                                Export.XML xml = new Export.XML();
                                throw new NotImplementedException("Il modulo XML non è implementato.");
                            case "rest":
                                if(arguments.ContainsKey("fq"))
                                {
                                    if (!String.IsNullOrWhiteSpace(arguments["fq"]))
                                    {

                                       Export.Rest rest = new Export.Rest(workgroup, arguments["fq"]);
                                    }
                                    else
                                    {
                                        throw new ArgumentException("Il parametro fq non può essere vuoto");
                                    }
                                }
                                else
                                {
                                    /*
                                    Volumi Archiviati true:
                                    Opere print archiviate
                                    f-PRJ_JOB_TYPE:type=["MBM"] f-PRJ_ELEMENT_MAIN_STATUS:"ARCHIVED" is:ELEMENT -volume:[6,14,13] -f-PRJ_C_ELEMENT_07_ISBN-ISSN:NULL -f-PRJ_C_ELEMENT_06_WBE:NULL


                                    Volumi Archiviati false:
                                    Opere ebook archiviate o meno e opere printe non archiviate

                                    (f-PRJ_JOB_TYPE:type=["EBOOK"] is:ELEMENT -volume:[6,14,13] -f-PRJ_C_ELEMENT_07_ISBN-ISSN:NULL -f-PRJ_C_ELEMENT_06_WBE:NULL) OR (f-PRJ_JOB_TYPE:type=["MBM"] -f-PRJ_ELEMENT_MAIN_STATUS:"ARCHIVED" is:ELEMENT -volume:[6,14,13] -f-PRJ_C_ELEMENT_07_ISBN-ISSN:NULL -f-PRJ_C_ELEMENT_06_WBE:NULL)

                                    */

                                    bool volumiArchiviati = false;
                                    if (arguments.ContainsKey("archived"))
                                    {
                                        bool.TryParse(arguments["archived"], out volumiArchiviati);
                                    }
                                    Export.Rest rest = new Export.Rest(workgroup, volumiArchiviati);
                                }

                                break;
                            case "insertdatecsv":
                                if (arguments.ContainsKey("fq"))
                                {
                                    //metto gli ids di tutti i dataset attivi
                                    if (!String.IsNullOrWhiteSpace(arguments["fq"]))
                                    {
                                        StringBuilder sb = new StringBuilder();

                                        var payloader = new Export.PayLoader(workgroup);
                                        payloader.Load(arguments["fq"]);
                                        payloader.ForeachPayload((p) =>
                                        {
                                            if(p.assets != null)
                                            {
                                                foreach (var asset in p.assets)
                                                {
                                                    sb.AppendLine(asset.dataCaricamento + ";" + asset.link_asset);
                                                }
                                            }
                                            
                                            if(p.copertine_promo != null)
                                            {
                                                foreach (var copertinaPromo in p.copertine_promo)
                                                {
                                                    sb.AppendLine(copertinaPromo.dataCaricamento + ";" + copertinaPromo.link_asset);
                                                }
                                            }
                                            
                                            if(p.estrattoPdf != null)
                                                sb.AppendLine(p.estrattoPdf.dataCaricamento + ";" + p.estrattoPdf.link_asset);

                                            if(p.autori.IsNotNullOrEmpty())
                                            {
                                                foreach (var autore in p.autori)
                                                {
                                                    if(!String.IsNullOrWhiteSpace(autore.url))
                                                    {
                                                        //probabili doppioni
                                                        sb.AppendLine(autore.dataCaricamento + ";" + autore.url);
                                                    }
                                                }
                                            }
                                        });

                                        System.IO.File.WriteAllText(System.IO.Path.Combine(Properties.Settings.Default.PAYLOAD_JSON_PATH, String.Format(@"dataCariamento_{0}.csv", DateTime.Now.ToString(Export.Configuration.LONG_DATETIME_FORMAT))), sb.ToString());
                                    }
                                    else
                                    {
                                        throw new ArgumentException("Il parametro fq non può essere vuoto");
                                    }
                                }
                                else
                                {
                                    throw new ArgumentException("Il parametro fq è obbligatorio");
                                }
                                break;
                        }
                    }
                }        
            }
        }
    }
}
