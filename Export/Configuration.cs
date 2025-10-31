using Hyphen.ChalcoNet.IDB.Model.Plan;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using IDBM = Hyphen.ChalcoNet.IDB.Model;
using IDBS = Hyphen.ChalcoNet.IDB.Model.Assets.Serialization;
using CNM = Hyphen.ChalcoNet.Model;
using Hyphen.ChalcoNet.IDB.Model;

namespace Mondadori.BrandLife.PRJ.BMonitor.Export
{
    public class Configuration
    {
        //per la lettura delle date da DB, per il formato di dataCaricamento degli asset in export e per il salvataggio del json
        public const string LONG_DATETIME_FORMAT = "yyyyMMddHHmmss";
        //per gli stati workflow
        public const string SHORT_DATETIME_FORMAT = "yyyyMMdd";

        public const string LINK_CHAIN_AUTORI = "autori";
        public const string LINK_CHAIN_MAIN_IMAGE_AUTORE = "mainImageAutore";
        public const string LINK_CHAIN_MAIN_IMAGE = "mainImage";
        public const string LINK_CHAIN_PROJECT = "project";
        public const string LINK_CHAIN_ESTRATTO_PDF = "estrattoPdf";
        public const string LINK_CHAIN_COVER_PROMO = "coverPromo";
        public const string QUERY_CHAIN_ELEMENT_IMAGES = "elementImages";
        public const string QUERY_CHAIN_BOOK = "book";
        
        private readonly IDBM.Workgroup _workgroup;

        public IDBM.Volume VolumeBooks { get; private set; }
        public IDBM.Metadata MetadataISBN { get; private set; }
        public IDBM.Metadata MetadataSinossi { get; private set; }
        public IDBM.Metadata MetadataQuarto { get; private set; }
        public IDBM.Metadata MetadataTitolo { get; private set; }
        public IDBM.Metadata MetadataTitoloCompleto { get; private set; }
        public IDBM.Metadata MetadataSottotitolo { get; private set; }
        public IDBM.Metadata MetadataLinkMainImage { get; private set; }
        public IDBM.Metadata MetadataLinkSchedaAutore { get; private set; }
        public IDBM.Metadata MetadataAuthorName { get; private set; }
        public IDBM.Metadata MetadataAuthorCognome { get; private set; }
        public IDBM.Metadata MetadataAuthorBiografia { get; private set; }
        public IDBM.Metadata MetadataElementMainStatus { get; }
        public IDBM.Metadata MetadataElementStatus { get; private set; }
        public IDBM.Metadata MetadataWBE { get; private set; }
        public IDBM.Metadata MetadataPrjISBN { get; private set; }
        public IDBM.Metadata MetadataClassCode { get; private set; }
        public IDBM.Metadata MetadataPreordine { get; private set; }
        public IDBM.Metadata MetadataPrjElementType { get; private set; }
        public IDBM.Metadata MetadataElementSinossi { get; private set; }
        public IDBM.Metadata MetadataElementQuarto { get; private set; }
        public IDBM.Metadata MetadataElementTitolo { get; private set; }
        public IDBM.Metadata MetadataElementTitoloCompleto { get; private set; }
        public IDBM.Metadata MetadataElementSottotitolo { get; private set; }
        public IDBM.Metadata MetadataElementDivisione { get; private set; }
        public IDBM.Metadata MetadataPrjElementId { get; private set; }
        public IDBM.Metadata MetadataPrjLastDefUploadEbook { get; private set; }
        public IDBM.Metadata MetadataProjectElementLinks { get; private set; }
        public IDBM.Metadata MetadataProjectPromoLinks { get; private set; }
        public IDBM.Metadata MetadataAssetType { get; private set; }
        public IDBM.Metadata MetadataSubmitter { get; private set; }
        public IDBM.Metadata MetadataPrjJobType { get; private set; }
        public IDBM.Metadata MetadataPrjCodSocieta { get; private set; }

        private readonly Logger _logger = LogManager.GetCurrentClassLogger();

        private bool _volumiArchiviati;

        private Hyphen.ChalcoNet.Model.ContextualizedConfiguration contextualizedConfiguration;

        int currentDatasetVersion = -1;
        string baseUrl;
        string idbSettingsDatasetVersion;

        string hashGroupKey;


        Dictionary<string, bool> businessUnitToExport = new Dictionary<string, bool>();

        public Configuration(IDBM.Workgroup workgroup, bool volumiArchiviati)
        {
            _workgroup = workgroup;

            VolumeBooks = _workgroup.Volumes.GetByName(Properties.Settings.Default.IDB_VOLUME_BOOK_NAME);

            MetadataISBN = _workgroup.Metadata.GetByName("ScLib_ISBN_SAP", true);
            MetadataSinossi = _workgroup.Metadata.GetByName("ScLib_Sinossi", true);
            MetadataQuarto = _workgroup.Metadata.GetByName("ScLib_DescrizioneBreve", true);
            MetadataTitolo = _workgroup.Metadata.GetByName("ScLib_COP_Titolo", true);
            MetadataTitoloCompleto = _workgroup.Metadata.GetByName("ScLib_Titolo", true);
            MetadataSottotitolo = _workgroup.Metadata.GetByName("ScLib_COP_Sottotitolo", true);

            MetadataLinkMainImage = _workgroup.Metadata.GetByName("Item_MainImage_Link", true);
            MetadataLinkSchedaAutore = _workgroup.Metadata.GetByName("ScLib_IdSchAutore", true);

            MetadataAuthorName = _workgroup.Metadata.GetByName("ScAut_Nome", true);
            MetadataAuthorCognome = _workgroup.Metadata.GetByName("ScAut_Cognome", true);
            MetadataAuthorBiografia = _workgroup.Metadata.GetByName("ScAut_BiografiaEstesa", true);

            MetadataElementMainStatus = _workgroup.Metadata.GetByName("PRJ_ELEMENT_MAIN_STATUS", true);
            MetadataElementStatus = _workgroup.Metadata.GetByName("PRJ_ELEMENT_STATUS", true);
            MetadataWBE = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_06_WBE", true);
            MetadataPrjISBN = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_07_ISBN-ISSN", true);
            MetadataClassCode = _workgroup.Metadata.GetByName("PRJ_C_808_COD_CLASSE", true);
            MetadataPreordine = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_925_PREORDINE", true);
            MetadataPrjElementType = _workgroup.Metadata.GetByName("PRJ_ELEMENT_TYPE", true);
            MetadataElementSinossi = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_263_COPTrama", true);
            MetadataElementQuarto = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_298_DescrizioneBreve", true);
            MetadataElementTitolo = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_242_COPTITOLO", true);
            MetadataElementTitoloCompleto = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_01_TITOLOBMONITOR", true);
            MetadataElementSottotitolo = _workgroup.Metadata.GetByName("PRJ_C_ELEMENT_243_COPSOTTOTITOLO", true);
            MetadataElementDivisione = _workgroup.Metadata.GetByName("PRJ_CUSTOMER_CONTACTS", true);
            MetadataPrjElementId = _workgroup.Metadata.GetByName("PRJ_ELEMENT_ID", true);
            MetadataPrjLastDefUploadEbook = _workgroup.Metadata.GetByName("LASTDATE_UPLOAD_DEF_EBOOK", true);

            MetadataProjectElementLinks = _workgroup.Metadata.GetByName("PRJ_PROJECT_ELEMENTS_LINKS", true);
            MetadataProjectPromoLinks = _workgroup.Metadata.GetByName("PRJ_C_PROMO_LINKS", true);

            MetadataAssetType = _workgroup.Metadata.GetByName("AssetType", true);
            MetadataSubmitter = _workgroup.Metadata.GetByName("SUBMITTER", true);
            MetadataPrjJobType = _workgroup.Metadata.GetByName("PRJ_JOB_TYPE", true);
            MetadataPrjCodSocieta = _workgroup.Metadata.GetByName("PRJ_C_804_COD_SOCIETA", true);

            _volumiArchiviati = volumiArchiviati;

            contextualizedConfiguration = workgroup.AppConfiguration.GetContext("Mondadori.BrandLife.PRJ.BMonitor.Export");

            baseUrl = contextualizedConfiguration.GetSetting<string>(Properties.Settings.Default.IDB_SETTINGS_BASE_URL);
            if (String.IsNullOrEmpty(baseUrl))
            {
                throw new Exception("Invalid MBM URL setting: " + Properties.Settings.Default.IDB_SETTINGS_BASE_URL);
            }

            businessUnitToExport = workgroup.Metadata.GetByName("PRJ_CUSTOMER_CONTACTS").AnagValues.ToDictionary(x => x.Value.ToString(), y => y.ExtendedFields[PayLoader.PRJ_CUSTOMER_CONTACTS_EXTENDED_BUSINESSUNIT_DISABLED]?.ToString() != "True");

            _logger.Info("Business Unit to Export");
            foreach (var businessUnit in businessUnitToExport)
            {
                _logger.Info("{0} => {1}", businessUnit.Key, businessUnit.Value);
            }

            idbSettingsDatasetVersion = Properties.Settings.Default.IDB_SETTINGS_DATASET_VERSION;
            if(String.IsNullOrEmpty(idbSettingsDatasetVersion))
            {
                throw new Exception("Invalid dataset version setting: " + idbSettingsDatasetVersion);
            }
            if(volumiArchiviati)
            {
                idbSettingsDatasetVersion = idbSettingsDatasetVersion + "_ARCHIVED";
            }

            hashGroupKey = Properties.Settings.Default.DATASET_HASH_GROUP_KEY;
            if(String.IsNullOrEmpty(hashGroupKey))
            {
                throw new Exception("Invalid hash group key setting: " + hashGroupKey);
            }
            if (volumiArchiviati)
            {
                hashGroupKey = hashGroupKey + "_ARCHIVED";
            }

            currentDatasetVersion = contextualizedConfiguration.GetSetting<int>(idbSettingsDatasetVersion);
        }

        public Hyphen.ChalcoNet.Model.ContextualizedConfiguration ContextualizedConfiguration
        {
            get
            {
                return contextualizedConfiguration;
            }
        }

        public Dictionary<string, bool> GetBusinessUnitToExport()
        {
            return businessUnitToExport;
        }

        public string GetBaseUrl()
        {
            return baseUrl;
        }

        public string GetHashGroupKey()
        {
            return hashGroupKey;
        }

        public int GetCurrentDatasetVersion()
        {
            return currentDatasetVersion;
        }

        public void IncreaseDatasetVersion(int increasedDatasetVersion)
        {
            contextualizedConfiguration.SetSettingValue(idbSettingsDatasetVersion, CNM.SettingsRepository.Database, increasedDatasetVersion);
        }

        public void RollbackDatasetVersion()
        {
            if(currentDatasetVersion >= 0)
            {
                contextualizedConfiguration.SetSettingValue(idbSettingsDatasetVersion, CNM.SettingsRepository.Database, currentDatasetVersion);
            }
            else
            {
                throw new Exception("Cannot rollback dataset version because it is not set");
            }
        }

        public string GetElementAssetsFullQuery()
        {
            return "is:DEFINITIVI volume:{volumeId} f-" + MetadataPrjElementId.Name + ":{metadata(" + MetadataPrjElementId.Name + ")}";
        }

        public string GetEstrattoPdfFilter()
        {
            return MetadataAssetType.ID + ":[\"ESTRATTO PDF\"]";
        }

        public string GetPrintBookFullQuery()
        {
            return "is:BOOK volume:" + VolumeBooks.ID + " name:\"{metadata(" + MetadataPrjISBN.Name + ")}\"";
        }

        public string GetCoverPromoFilter()
        {
            return $"name:[\"cover.jpg\",\"cover_gra.jpg\",\"cover_med.jpg\",\"cover_pic.jpg\",\"cover_web.jpg\",\"quarta.jpg\",\"dorso.jpg\"]";
        }

        //come da documento di specifica del 02/12/2025 si chiede di calcolare l'md5 solo sulle specifiche 
         /*•	ScLib_Sinossi che corrisponde al campo “Trama” della sezione “Libro” della Scheda Libro.
            •	ScLib_COP_Biografia, (ScAut_BiografiaEstesa) che corrisponde al campo “Biografia” della sezione “Autore” della Scheda Libro
        */

        public IDBS.ReaderConfig GetExportReaderConfig()
        {
            return getReaderConfig(true, false);
        }

        public IDBS.ReaderConfig GetDatasetReaderConfig()
        {
            return getReaderConfig(!_volumiArchiviati, true);
        }

        public bool VolumiArchiviati
        {
            get { return _volumiArchiviati; }
        }

        private IDBS.ReaderConfig getReaderConfig(bool assets, bool forDataset)
        {
            var printBookFieldsToRead = new List<int>()
            {
                MetadataISBN.ID,
                MetadataSinossi.ID,
                MetadataQuarto.ID
            };

            // CR 23259 - 2025 - 05 - 21 rimozione di questi campi dal calcolo dell'md5 per l'asset book
            if (!forDataset)
            {
                printBookFieldsToRead.Add(MetadataTitolo.ID);
                printBookFieldsToRead.Add(MetadataTitoloCompleto.ID);
                printBookFieldsToRead.Add(MetadataSottotitolo.ID);
            }

            IDBS.ReaderConfig printBookReaderConfig = new IDBS.ReaderConfig()
            {
                Info = IDBS.ReadInfo.AssetInfo | IDBS.ReadInfo.Metadata,
                Fields = printBookFieldsToRead,
                AssetLinkChain = new List<IDBS.AssetLinkChainItem>()
                {
                    new IDBS.AssetLinkChainItem()
                    {
                        Key = LINK_CHAIN_AUTORI,
                        MetadataLink = MetadataLinkSchedaAutore.ID,
                        Config = new IDBS.ReaderConfig()
                        {
                            Info = IDBS.ReadInfo.AssetInfo | IDBS.ReadInfo.Metadata,
                            Fields = new List<int>()
                            {
                                MetadataAuthorName.ID,
                                MetadataAuthorCognome.ID,
                                MetadataAuthorBiografia.ID
                            },
                            AssetLinkChain = assets ? new List<IDBS.AssetLinkChainItem>()
                            {
                                new IDBS.AssetLinkChainItem()
                                {
                                    Key = LINK_CHAIN_MAIN_IMAGE_AUTORE,
                                    MetadataLink = MetadataLinkMainImage.ID,
                                    Config = new IDBS.ReaderConfig()
                                    {
                                        Info = IDBS.ReadInfo.AssetInfo
                                    }
                                }
                            } : null
                        }
                    }
                }
            };

            if (assets)
            {
                printBookReaderConfig.AssetLinkChain.Add(new IDBS.AssetLinkChainItem()
                {
                    Key = LINK_CHAIN_MAIN_IMAGE,
                    MetadataLink = MetadataLinkMainImage.ID,
                    Config = new IDBS.ReaderConfig()
                    {
                        Info = IDBS.ReadInfo.AssetInfo
                    }
                });
            }

            var elementFieldsToRead = new List<int>()
            {
                MetadataWBE.ID,
                MetadataPrjISBN.ID,
                MetadataElementMainStatus.ID,
                MetadataElementStatus.ID,
                MetadataPrjElementType.ID,
                MetadataClassCode.ID,
                MetadataPreordine.ID,
                MetadataElementSinossi.ID,
                MetadataPrjElementId.ID,
                MetadataPrjLastDefUploadEbook.ID,
                MetadataPrjCodSocieta.ID
            };

            // CR 23259 - 2025 - 05 - 21 rimozione di questi campi dal calcolo dell'md5 dell'element
            if (!forDataset)
            {
                elementFieldsToRead.Add(MetadataElementTitoloCompleto.ID);
                elementFieldsToRead.Add(MetadataElementDivisione.ID);
                elementFieldsToRead.Add(MetadataElementQuarto.ID);
                elementFieldsToRead.Add(MetadataElementTitolo.ID);
                elementFieldsToRead.Add(MetadataElementSottotitolo.ID);
            }

            IDBS.ReaderPageConfig elementReaderConfig = new IDBS.ReaderPageConfig()
            {
                ItemPerPage = 100,
                Info = IDBS.ReadInfo.AssetInfo | IDBS.ReadInfo.Metadata | IDBS.ReadInfo.ExtendedFields | IDBS.ReadInfo.PopupLanguages,
                Fields = elementFieldsToRead,
                AssetLinkChain = new List<IDBS.AssetLinkChainItem>()
                {
                    new IDBS.AssetLinkChainItem()
                    {
                        Key = LINK_CHAIN_PROJECT,
                        MetadataLink = MetadataProjectElementLinks.ID,
                        Config = new IDBS.ReaderConfig()
                        {
                            Info = IDBS.ReadInfo.AssetInfo,
                            AssetLinkChain = assets ? new List<IDBS.AssetLinkChainItem>()
                            {
                                new IDBS.AssetLinkChainItem()
                                {
                                    Key = LINK_CHAIN_ESTRATTO_PDF,
                                    QueryFilter = GetEstrattoPdfFilter(),
                                    Config = new IDBS.ReaderConfig()
                                    {
                                        Info = IDBS.ReadInfo.AssetInfo
                                    },
                                    MetadataLink = MetadataProjectPromoLinks.ID
                                },
                                new IDBS.AssetLinkChainItem()
                                {
                                    Key = LINK_CHAIN_COVER_PROMO,
                                    QueryFilter = GetCoverPromoFilter(),
                                    Config = new IDBS.ReaderConfig()
                                    {
                                        Info = IDBS.ReadInfo.AssetInfo
                                    },
                                    MetadataLink = MetadataProjectPromoLinks.ID
                                }
                            } : null
                        }
                    }
                },
                QueryChain = new List<IDBS.QueryChainItem>()
                {

                    new IDBS.QueryChainItem()
                    {
                        MaxItems = 0,
                        Key = QUERY_CHAIN_BOOK,
                        QueryFilter = GetPrintBookFullQuery(),
                        Config = printBookReaderConfig
                    }
                }
            };

            if (assets)
            {
                elementReaderConfig.QueryChain.Add(new IDBS.QueryChainItem()
                {
                    MaxItems = 0,
                    Key = QUERY_CHAIN_ELEMENT_IMAGES,
                    QueryFilter = GetElementAssetsFullQuery(),
                    Config = new IDBS.ReaderConfig()
                    {
                        Info = IDBS.ReadInfo.AssetInfo | IDBS.ReadInfo.Metadata,
                        Fields = new List<int>() { MetadataSubmitter.ID }
                    }
                });
            }

            return elementReaderConfig;
        }
    }
}
