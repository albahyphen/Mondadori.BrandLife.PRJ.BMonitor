using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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
using System.Globalization;


namespace Mondadori.BrandLife.PRJ.BMonitor.Export
{
    public class PayLoader
    {
        NLog.Logger logger = NLog.LogManager.GetLogger(typeof(PayLoader).FullName);

        const string STATUS_COMPLETED = "COMPLETED";
        const string STATUS_DRAFT = "DRAFT";
        const string STATUS_INERROR = "INERROR";
        const string STATUS_INPROGRESS = "INPROGRESS";
        const string STATUS_PARTIALLYCOMPLETED = "PARTIALLYCOMPLETED";
        const string STATUS_ARCHIVED = "ARCHIVED";
        const string STATUS_PUBLISHED = "PUBLISHED";

        public const string PRJ_CUSTOMER_CONTACTS_EXTENDED_BUSINESSUNIT_DISABLED = "DisabledForBMonitor";

        private Dictionary<string, string> statusLabels = new Dictionary<string, string>()
        {
            { STATUS_COMPLETED, "Completo" },
            { STATUS_DRAFT, "Nuovo/Vuoto" },
            { STATUS_INERROR, "Definitivi Rifiutati/Ciano Caricata" },
            { STATUS_INPROGRESS, "Da Completare" },
            { STATUS_PARTIALLYCOMPLETED, "Definitivi Approvati e Nativi Mancanti" },
            { STATUS_ARCHIVED, "Archiviato" }
        };

        private Dictionary<string, string> statusColors = new Dictionary<string, string>()
        {
            { STATUS_COMPLETED, "#8FCE00" },
            { STATUS_DRAFT, "#FFFFFF" },
            { STATUS_INERROR, "#FF0000" },
            { STATUS_INPROGRESS, "#FFA500" },
            { STATUS_PARTIALLYCOMPLETED, "#00C0FF" },
            { STATUS_ARCHIVED, "#808080" }
        };

        public const string PREORDINE_SI = "Y";
        public const string PREORDINE_IDB_SI = "SI";
        public const string PREORDINE_NO = "N";
        public const string PREORDINE_IDB_NO = "NO";

        IDBM.Workgroup workgroup;

        Configuration configuration;

        List<PayLoad.ElementBook> payloads = new List<PayLoad.ElementBook>();

        public PayLoader(IDBM.Workgroup workgroup, bool volumiArchiviati)
        {
            this.workgroup = workgroup;
            configuration = new Configuration(workgroup, volumiArchiviati);
        }

        public PayLoader(IDBM.Workgroup workgroup) : this(workgroup, false)
        {
        }

        public Configuration Configuration
        {
            get
            {
                return configuration;
            }
        }

        public List<PayLoad.ElementBook> Payloads
        {
            get
            {
                return payloads;
            }
        }

        public void ForeachPayload(Action<PayLoad.ElementBook> action)
        {
            foreach(PayLoad.ElementBook elementBook in payloads)
            {
                action(elementBook);
            }
        }

        private int datasetId;

        public int DatasetId
        {
            get
            {
                return datasetId;
            }
        }

        internal int Load(string fullQuery)
        {
            List<int> elementIds = new List<int>();

            IDBS.AssetReader elementsReader = null;

            int latestDatasetVersion = 0;

            Hyphen.ChalcoNet.IDB.Datasets.Model.DatasetSource source = null;

            if (String.IsNullOrWhiteSpace(fullQuery))
            {

                string elementFullqueryVolumeFilter = String.Empty;

                List<int> volumesToIgnore = new List<int>();
                /*nascondo volumi per ricerca ELEMENT da BOOK
                    * 
                    * x_Recycle
                    * xCOVERS
                    * xPROJECTS
                    * 
                    */
                for (int i = 0; i < Properties.Settings.Default.IDB_VOLUME_TO_IGNORE.Count; i++)
                {
                    volumesToIgnore.Add(workgroup.Volumes.GetByName(Properties.Settings.Default.IDB_VOLUME_TO_IGNORE[i], true).ID);
                }
                if (volumesToIgnore.Count > 0)
                    elementFullqueryVolumeFilter = String.Format("-volume:[{0}]", String.Join(",", volumesToIgnore));

                string elementsFullQuery;

                if(!configuration.VolumiArchiviati)
                {
                    elementsFullQuery = $"(f-{configuration.MetadataPrjJobType.Name}:type=[\"EBOOK\"] is:ELEMENT " + elementFullqueryVolumeFilter + " -f-" + configuration.MetadataPrjISBN.Name + ":NULL" + " -f-" + configuration.MetadataWBE.Name + ":NULL)" + 
                        " OR " +
                        $"(f-{configuration.MetadataPrjJobType.Name}:type=[\"MBM\"] -f-{configuration.MetadataElementMainStatus.Name}:\"ARCHIVED\" is:ELEMENT " + elementFullqueryVolumeFilter + " -f-" + configuration.MetadataPrjISBN.Name + ":NULL" + " -f-" + configuration.MetadataWBE.Name + ":NULL)";
                }
                else
                {
                    elementsFullQuery = $"f-{configuration.MetadataPrjJobType.Name}:type=[\"MBM\"] f-{configuration.MetadataElementMainStatus.Name}:" + "\"ARCHIVED\" is:ELEMENT " + elementFullqueryVolumeFilter + " -f-" + configuration.MetadataPrjISBN.Name + ":NULL" + " -f-" + configuration.MetadataWBE.Name + ":NULL";
                }

                logger.Trace("Dataset Element FQ: {0}", elementsFullQuery);

                IDBS.SearchQuery elementSq = new IDBS.SearchQuery(workgroup, elementsFullQuery);

                Hyphen.ChalcoNet.IDB.Datasets.Model.DatasetModel syncModel = new Hyphen.ChalcoNet.IDB.Datasets.Model.DatasetModel(workgroup.IDB);

                source = syncModel.Sources.AddOrUpdate(new Hyphen.ChalcoNet.IDB.Datasets.Model.DatasetSourceFactory()
                {
                    FullQuery = elementsFullQuery,
                    Name = configuration.GetHashGroupKey(),
                    ReaderConfig = configuration.GetDatasetReaderConfig(),
                    Workgroup = workgroup
                });

                logger.Debug("Start at: {0}", DateTime.Now.ToShortTimeString());

                source.Process();

                logger.Debug("End at: {0}", DateTime.Now.ToShortTimeString());

                latestDatasetVersion = source.Version;
                
                string datasetFq = String.Format("dataset:{0} dataset-version:{1}..{2}", source.ID, configuration.GetCurrentDatasetVersion(), latestDatasetVersion);
                logger.Debug("Dataset fullquery: {0}", datasetFq);
                IDBS.SearchQuery datasetSq = new IDBS.SearchQuery(workgroup, datasetFq);
                elementsReader = new IDBS.AssetReader(datasetSq);

                datasetId = source.ID;
            }
            else
            {
                elementsReader = new IDBS.AssetReader(new IDBS.SearchQuery(workgroup, fullQuery));
            }

            elementsReader.SetConfiguration(configuration.GetExportReaderConfig());

            elementsReader.Freeze();

            string baseUrl = configuration.GetBaseUrl();

            Func<bool, IDBS.LightWeightAsset, IDBS.LightWeightAsset, IDBS.LightWeightAsset, PayLoad.ElementBook> createPayload = (isEbook, element, project, book) =>
            {
                PayLoad.ElementBook payload = new PayLoad.ElementBook();

                payload.Guid = element.Guid;

                string payloadSinossi = "";
                string payloadQuarto = "";
                string payloadTitolo = "";
                string payloadTitoloCompleto = "";
                string payloadSottotitolo = "";
                PayLoad.Autore[] autori = new PayLoad.Autore[0];

                PayLoad.Workflow workFlow = new PayLoad.Workflow();
                workFlow = getWorkflowStatus(element, isEbook, configuration.MetadataElementMainStatus, configuration.MetadataElementStatus, configuration.MetadataPrjElementType, configuration.MetadataPrjLastDefUploadEbook);

                IDBS.LightWeightMetadata lwmdDivisione = element.GetMetadata(configuration.MetadataElementDivisione);

                if (isEbook)
                {
                    logger.Debug("Element is EBOOK");

                    payload.ebook = true;

                    if (workFlow.stato == STATUS_COMPLETED || workFlow.stato == STATUS_PARTIALLYCOMPLETED)
                    {
                        payload.dataOkLaboratorio = workFlow.dataStato;
                        payload.dataOkPubblicazione = workFlow.dataStato;
                    }

                    payloadSinossi = element.GetMetadata(configuration.MetadataElementSinossi).GetStringValues().FirstOrDefault();
                    payloadQuarto = element.GetMetadata(configuration.MetadataElementQuarto).GetStringValues().FirstOrDefault();
                    payloadTitolo = element.GetMetadata(configuration.MetadataElementTitolo).GetStringValues().FirstOrDefault();
                    payloadTitoloCompleto = element.GetMetadata(configuration.MetadataElementTitoloCompleto).GetStringValues().FirstOrDefault();
                    payloadSottotitolo = element.GetMetadata(configuration.MetadataElementSottotitolo).GetStringValues().FirstOrDefault();

                    string preordine = getPreordine(element.GetMetadata(configuration.MetadataPreordine));
                    payload.flagPreordine = preordine;
                }
                else
                {
                    logger.Debug("Element is PRINT");

                    payload.ebook = false;

                    payloadSinossi = book.GetMetadata(configuration.MetadataSinossi).GetStringValues().FirstOrDefault();
                    payloadQuarto = book.GetMetadata(configuration.MetadataQuarto).GetStringValues().FirstOrDefault();
                    payloadTitolo = book.GetMetadata(configuration.MetadataTitolo).GetStringValues().FirstOrDefault();
                    payloadTitoloCompleto = book.GetMetadata(configuration.MetadataTitoloCompleto).GetStringValues().FirstOrDefault();
                    payloadSottotitolo = book.GetMetadata(configuration.MetadataSottotitolo).GetStringValues().FirstOrDefault();

                    autori = book.GetLinkedAssets(Configuration.LINK_CHAIN_AUTORI).Select(a =>
                    {
                        PayLoad.Autore autore = new PayLoad.Autore();
                        autore.nome = a.GetMetadata(configuration.MetadataAuthorName).GetStringValues().FirstOrDefault();
                        autore.cognome = a.GetMetadata(configuration.MetadataAuthorCognome).GetStringValues().FirstOrDefault();
                        autore.bibliografia = a.GetMetadata(configuration.MetadataAuthorBiografia).GetStringValues().FirstOrDefault();
                        autore.id = getAuthorMbmID(a.Name);

                        var mainImageAutore = a.GetLinkedAssets(Configuration.LINK_CHAIN_MAIN_IMAGE_AUTORE).FirstOrDefault();
                        if (mainImageAutore != null)
                        {
                            logger.Trace("Found main image for AUTHOR \"{0}\" (id: {1})", mainImageAutore.Name, mainImageAutore.ID);
                            autore.url = getApiLink(mainImageAutore, EnumApiLinkTypes.File, baseUrl);
                            autore.dataCaricamento = mainImageAutore.InsertedDate.ToString(Configuration.LONG_DATETIME_FORMAT);
                        }
                        else
                        {
                            logger.Trace("Main Image for AUTHOR not found");
                        }

                        return autore;

                    }).ToArray();

                    var assetEstrattoPfd = project.GetLinkedAssets(Configuration.LINK_CHAIN_ESTRATTO_PDF).FirstOrDefault();
                    if (assetEstrattoPfd != null)
                    {
                        payload.estrattoPdf = new PayLoad.Asset()
                        {
                            nomefile = assetEstrattoPfd.Name,
                            estensione = System.IO.Path.GetExtension(assetEstrattoPfd.Name),
                            link_asset = getApiLink(assetEstrattoPfd, EnumApiLinkTypes.File, baseUrl),
                            dimensione = assetEstrattoPfd.Size,
                            dataCaricamento = assetEstrattoPfd.InsertedDate.ToString(Configuration.LONG_DATETIME_FORMAT)
                        };
                    }
                    else
                    {
                        logger.Debug("Estratto PDF not found");
                    }

                    List<PayLoad.Asset> coversPromo = new List<PayLoad.Asset>();
                    project.GetLinkedAssets(Configuration.LINK_CHAIN_COVER_PROMO).ForEach(coverPromo =>
                    {
                        coversPromo.Add(new PayLoad.Asset()
                        {
                            nomefile = coverPromo.Name,
                            estensione = System.IO.Path.GetExtension(coverPromo.Name),
                            link_asset = getApiLink(coverPromo, EnumApiLinkTypes.File, baseUrl),
                            dimensione = coverPromo.Size,
                            dataCaricamento = coverPromo.InsertedDate.ToString(Configuration.LONG_DATETIME_FORMAT)
                        });
                    });

                    payload.copertine_promo = coversPromo.ToArray();
                }

                //copio la data di workflow.dataStato in questi 2 attributi
                payload.dataOkCopertina = workFlow.dataStato;
                payload.dataOkTesto = workFlow.dataStato;

                logger.Debug("Workflow status for element {0} (id: {1}) => {2}", element.Name, element.ID, workFlow.ToString());
                payload.workFlow = workFlow;

                payload.sinossi = payloadSinossi;
                payload.quarta = payloadQuarto;
                payload.titolo = payloadTitolo;
                payload.titoloCompleto = payloadTitoloCompleto;
                payload.sottotitolo = payloadSottotitolo;
                payload.autori = autori;

                if (lwmdDivisione != null && lwmdDivisione.HasValue)
                {
                    string divisione = lwmdDivisione.GetBoxedValues().FirstOrDefault().GetField(IDBM.MetadataSubFieldType.Value).ToString();
                    payload.BusinessUnit = divisione;
                    payload.linkProject = getMbmUrl(project.ID, divisione, baseUrl, isEbook);
                }

                string isbn = element.GetMetadata(configuration.MetadataPrjISBN).GetStringValues().FirstOrDefault();
                payload.isbn = isbn;

                string wbe = element.GetMetadata(configuration.MetadataWBE).GetStringValues().FirstOrDefault();
                payload.wbe = wbe;

                string classeAnagrafica = element.GetMetadata(configuration.MetadataClassCode).GetStringValues().FirstOrDefault();
                payload.classeAnagrafica = classeAnagrafica;

                string codiceSocieta = element.GetMetadata(configuration.MetadataPrjCodSocieta).GetStringValues().FirstOrDefault();
                payload.codiceSocieta = codiceSocieta;

                List<PayLoad.Asset> elementAssets = new List<PayLoad.Asset>();
                IDBS.LightWeightAsset assetCoverJpg = null;
                foreach (var elementAsset in element.GetLinkedAssets(Configuration.QUERY_CHAIN_ELEMENT_IMAGES))
                {
                    //TROVO LA cover.jpg per L'EBOOK DIRETTAMENTE DA QUA QUANDO HO TROVATO GLI ASSETS DELL'ELEMENTO
                    if (isEbook && elementAsset.Name.Equals("cover.jpg", StringComparison.OrdinalIgnoreCase))
                    {
                        logger.Debug("Found cover.jpg for EBOOK \"{0}\" (id: {1})", elementAsset.Name, elementAsset.ID);
                        assetCoverJpg = elementAsset;
                    }

                    elementAssets.Add(new PayLoad.Asset()
                    {
                        nomefile = elementAsset.Name,
                        estensione = System.IO.Path.GetExtension(elementAsset.Name),
                        link_asset = getApiLink(elementAsset, EnumApiLinkTypes.File, baseUrl),
                        dimensione = elementAsset.Size,
                        userUpload = elementAsset.GetMetadata(configuration.MetadataSubmitter).GetStringValues().FirstOrDefault(),
                        dataCaricamento = elementAsset.InsertedDate.ToString(Configuration.LONG_DATETIME_FORMAT)
                    });
                }
                payload.assets = elementAssets.ToArray();

                //se non è EBOOK prendo come copertina la main image linkata al BOOK
                if (!isEbook)
                {
                    var mainImage = book.GetLinkedAssets(Configuration.LINK_CHAIN_MAIN_IMAGE).FirstOrDefault();
                    payload.copertine = getCopertine(mainImage, baseUrl).ToArray();
                }
                if (isEbook)
                {
                    if (assetCoverJpg != null)
                    {
                        payload.copertine = getCopertine(assetCoverJpg, baseUrl).ToArray();
                    }
                    else
                    {
                        logger.Warn("EBOOK has no cover.jpg");
                    }
                }

                return payload;
            };

            Dictionary<string, bool> businessUnitToExport = configuration.GetBusinessUnitToExport();

            foreach (var element in elementsReader.Assets)
            {
                logger.Info("Working on Element \"{0}\" (id: {1})", element.Name, element.ID);

                string prjType = element.GetMetadata(configuration.MetadataPrjElementType)?.GetBoxedValues().FirstOrDefault()?.GetField("type")?.ToString() ?? null;
                if (!String.IsNullOrEmpty(prjType))
                {
                    bool isEbook = prjType.Equals("EBOOK", StringComparison.OrdinalIgnoreCase);

                    //Cerco l'asset BOOK
                    var book = element.GetLinkedAssets("book").FirstOrDefault();

                    var project = element.GetLinkedAssets("project").FirstOrDefault();
                    if (project != null)
                    {
                        if (!isEbook)
                        {
                            if (book != null)
                            {
                                logger.Info("Working on book \"{0}\" (id: {1})", book.Name, book.ID);
                                var payload = createPayload(isEbook, element, project, book);
                                if (businessUnitToExport[payload.BusinessUnit])
                                {
                                    payloads.Add(payload);
                                }
                                else
                                {
                                    logger.Debug("BusinessUnit {0} not to export", payload.BusinessUnit);
                                }
                            }
                            else
                            {
                                logger.Warn("BOOK not found with ISBN: " + element.GetMetadata(configuration.MetadataPrjISBN).GetStringValues().FirstOrDefault());
                            }
                        }
                        else
                        {
                            var payload = createPayload(isEbook, element, project, book);
                            if (businessUnitToExport[payload.BusinessUnit])
                            {
                                payloads.Add(payload);
                            }
                            else
                            {
                                logger.Debug("BusinessUnit {0} not to export", payload.BusinessUnit);
                            }
                        }
                    }
                    else
                    {
                        logger.Warn("Element {0} (id:{1}) has no linked projects! ({2})", element.Name, element.ID, configuration.MetadataProjectElementLinks.Name);
                    }
                }
                else
                {
                    logger.Warn("Null type in " + configuration.MetadataPrjElementType.Name + " (idb id: " + element.ID + ")");
                }

                if (elementIds.Contains(element.ID))
                {
                    logger.Warn("Element has already been read: {0} ({1})", element.Name, element.ID);
                }
                else
                {
                    elementIds.Add(element.ID);
                }
            }

            elementsReader.Unfreeze();

            //salvo il job aggiornato
            source?.Save();


            return latestDatasetVersion;
        }

        private string getApiLink(IDBS.LightWeightAsset asset, EnumApiLinkTypes apiType, string baseUrl)
        {
            string link = String.Empty;
            Dictionary<string, object> vars = new Dictionary<string, object>();
            vars.Add("guid", asset.Guid);

            switch (apiType)
            {
                case EnumApiLinkTypes.File:
                    link = baseUrl + StringLib.Format(Properties.Settings.Default.API_FILE, vars);
                    break;
                case EnumApiLinkTypes.Thumb:
                    link = baseUrl + StringLib.Format(Properties.Settings.Default.API_THUMB, vars);
                    break;
                case EnumApiLinkTypes.Medium:
                    link = baseUrl + StringLib.Format(Properties.Settings.Default.API_MEDIUM, vars);
                    break;
                case EnumApiLinkTypes.Big:
                    link = baseUrl + StringLib.Format(Properties.Settings.Default.API_BIG, vars);
                    break;
            }

            logger.Debug("{0} url for asset id {1} = {2}", apiType.ToString(), asset.ID, link);

            return link;
        }

        private string getMbmUrl(int idPHJob, string divisione, string baseUrl, bool isEbook)
        {
            string url = String.Empty;
            Dictionary<string, object> vars = new Dictionary<string, object>();
            vars.Add("idAssetProject", idPHJob);
            vars.Add("divisione", divisione + (isEbook ? "_EBOOK" : ""));

            url = baseUrl + StringLib.Format(Properties.Settings.Default.URL_MBM, vars);

            logger.Debug("MBM url for job {0} = {1}", idPHJob, url);

            return url;
        }

        private List<PayLoad.Copertina> getCopertine(IDBS.LightWeightAsset assetCopertina, string baseUrl)
        {
            List<PayLoad.Copertina> res = new List<PayLoad.Copertina>();
            if (assetCopertina != null)
            {
                res.Add(new PayLoad.Copertina()
                {
                    id = assetCopertina.ID.ToString(),
                    tipo = PayLoad.EnumCopertinaTipo.BIG.ToString(),
                    link_immagine = getApiLink(assetCopertina, EnumApiLinkTypes.Big, baseUrl)
                });
                res.Add(new PayLoad.Copertina()
                {
                    id = assetCopertina.ID.ToString(),
                    tipo = PayLoad.EnumCopertinaTipo.NORMAL.ToString(),
                    link_immagine = getApiLink(assetCopertina, EnumApiLinkTypes.Medium, baseUrl)
                });
                res.Add(new PayLoad.Copertina()
                {
                    id = assetCopertina.ID.ToString(),
                    tipo = PayLoad.EnumCopertinaTipo.THUMB.ToString(),
                    link_immagine = getApiLink(assetCopertina, EnumApiLinkTypes.Thumb, baseUrl)
                });
            }
            return res;
        }
        private PayLoad.Workflow getWorkflowStatus(IDBS.LightWeightAsset element, bool isEbook, IDBM.Metadata metadataMainStatus, IDBM.Metadata metadataElementStatus, IDBM.Metadata metadataPrjElementType, IDBM.Metadata metadataPrjLastDefUploadEbook)
        {
            PayLoad.Workflow res = new PayLoad.Workflow();
            string colorCode = statusColors[STATUS_DRAFT];

            Func<IDBS.LightWeightMetadataValue, string> getStatusValue = (lwmMdValueStatus) =>
            {
                return lwmMdValueStatus.GetField(IDBM.MetadataSubFieldType.Value)?.ToString();
            };

            IDBS.LightWeightMetadata mainStatus = element.GetMetadata(metadataMainStatus);
            IDBS.LightWeightMetadata elementStatus = element.GetMetadata(metadataElementStatus);
            IDBS.LightWeightMetadata elementType = element.GetMetadata(metadataPrjElementType);
            IDBS.LightWeightMetadata elementEbookLastDevUpload = element.GetMetadata(metadataPrjLastDefUploadEbook);

            res.elemento = elementType.GetBoxedValues().FirstOrDefault().GetLocale("it-IT");

            string prjStatusValue;
            string statusValue = STATUS_DRAFT;
            DateTime statusDate = element.InsertedDate;
            if (mainStatus.HasValue)
            {
                var boxedPrjValue = mainStatus.GetBoxedValues().First();
                prjStatusValue = getStatusValue(boxedPrjValue);
                switch (prjStatusValue)
                {
                    case STATUS_ARCHIVED:
                        {
                            statusValue = statusLabels[STATUS_ARCHIVED];
                            statusDate = DateTime.ParseExact(boxedPrjValue.DateMod, Configuration.LONG_DATETIME_FORMAT, CultureInfo.InvariantCulture);
                            colorCode = statusColors[STATUS_ARCHIVED];
                            break;
                        }
                    case STATUS_PUBLISHED:
                        {
                            if (elementStatus.HasValue)
                            {
                                var statusBoxedValue = elementStatus.GetBoxedValues().First();
                                statusValue = getStatusValue(statusBoxedValue);

                                Func<bool, DateTime> getDataStatus = (readLastDefUpload) =>
                                {
                                    DateTime lastStatusDate;

                                    if (readLastDefUpload && elementEbookLastDevUpload.HasValue)//EBOOK e LASTDATE_UPLOAD_DEF_EBOOK has value
                                    {
                                        lastStatusDate = elementEbookLastDevUpload.GetValues<DateTime>().FirstOrDefault();
                                    }
                                    else//PRINT or EBOOK with certain status
                                    {
                                        lastStatusDate = DateTime.ParseExact(statusBoxedValue.DateMod, Configuration.LONG_DATETIME_FORMAT, CultureInfo.InvariantCulture);
                                    }
                                    return lastStatusDate;
                                };

                                switch (statusValue)
                                {
                                    case STATUS_COMPLETED:
                                        colorCode = statusColors[STATUS_COMPLETED];
                                        statusDate = getDataStatus(isEbook);
                                        break;
                                    case STATUS_INPROGRESS:
                                        colorCode = statusColors[STATUS_INPROGRESS];
                                        statusDate = getDataStatus(isEbook);
                                        break;
                                    case STATUS_PARTIALLYCOMPLETED:
                                        colorCode = statusColors[STATUS_PARTIALLYCOMPLETED];
                                        statusDate = getDataStatus(isEbook);
                                        break;
                                    case STATUS_DRAFT:
                                        colorCode = statusColors[STATUS_DRAFT];
                                        statusDate = getDataStatus(false);
                                        break;
                                    case STATUS_INERROR:
                                        colorCode = statusColors[STATUS_INERROR];
                                        statusDate = getDataStatus(false);
                                        break;
                                }
                            }
                            break;
                        }
                    default:
                        break;
                }
            }

            res.coloreStato = colorCode;
            res.stato = statusValue;
            res.dataStato = statusDate.ToString(Configuration.SHORT_DATETIME_FORMAT);

            return res;
        }

        private string getPreordine(IDBS.LightWeightMetadata lwmdPreordine)
        {
            string res = null;

            if (lwmdPreordine.HasValue)
            {
                string preordineIdbValue = lwmdPreordine.GetBoxedValues().First().GetField(IDBM.MetadataSubFieldType.Value).ToString();
                if (preordineIdbValue == PREORDINE_IDB_SI)
                    res = PREORDINE_SI;
                else if (preordineIdbValue == PREORDINE_IDB_NO)
                    res = PREORDINE_NO;
            }
            else //default value null
            {
                logger.Warn("EBook has no Preordine value");
            }

            return res;
        }

        private string getAuthorMbmID(string authorPhName)
        {
            return authorPhName.Split('@').Last();
        }

        public void SendMail(bool statusOk)
        {
            if (!String.IsNullOrEmpty(Properties.Settings.Default.MAIL_TEMPLATE_NAME_OK)
                && !String.IsNullOrEmpty(Properties.Settings.Default.MAIL_TEMPLATE_NAME_KO)
                && !String.IsNullOrEmpty(Properties.Settings.Default.MAIL_RECIPIENTS))
            {
                try
                {
                    Dictionary<string, string> mailVars = new Dictionary<string, string>();
                    mailVars.Add("DATE_TIME", DateTime.Now.ToLongDateString() + "<br>" + DateTime.Now.ToLongTimeString());

                    CNM.MailTemplateLocale mailTemplate = workgroup.IDB.ChalcoNet.MailTemplates.GetByNameAndWorkgroup(statusOk ?
                        Properties.Settings.Default.MAIL_TEMPLATE_NAME_OK :
                        Properties.Settings.Default.MAIL_TEMPLATE_NAME_KO, workgroup)
                        .LocaleTemplates[workgroup.Identity.User.Language];

                    string body = String.Join("<br>", payloads.Select(p => String.Format("\"{0}\" ({1})  -  ebook = {2}  -  stato = {3} {4}", p.titolo, p.wbe, p.ebook, p.workFlow.stato, !String.IsNullOrWhiteSpace(p.KOMessage) ? "<font color=\"" + (p.ToRetry ? "#FF0000" : "#E1B436") + "\">" + p.KOMessage + "</font>" : "")).Distinct());
                    
                    if(!Properties.Settings.Default.SEND_REQUEST)
                    {
                        body = "<b>SCARICO: NON INVIO A BOMONITOR:</b><br><br>" + body;
                    }
                    mailVars.Add("BODY", body);

                    var notification = workgroup.IDB.ChalcoNet.Notifications.Send(
                        Properties.Settings.Default.MAIL_RECIPIENTS,
                        mailTemplate,
                        mailVars);

                    logger.Debug("Mail sent: " + notification.ID);
                }
                catch (Exception exc)
                {
                    logger.Error(exc, "Send mail failed. recipients: {0}, templateName: {1}", Properties.Settings.Default.MAIL_RECIPIENTS, Properties.Settings.Default.MAIL_TEMPLATE_NAME_OK);
                }
            }
        }
    }
}
