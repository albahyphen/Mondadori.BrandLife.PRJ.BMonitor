using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Mondadori.BrandLife.PRJ.BMonitor.Export
{
    public class PayLoad
    {
        public class ElementBook
        {
            public string wbe { get; set; }
            public string isbn { get; set; }
            public bool ebook { get; set; }
            public string classeAnagrafica { get; set; }
            public string flagPreordine { get; set; }
            public string sinossi { get; set; }
            public string quarta { get; set; }
            public string titolo { get; set; }
            public string titoloCompleto { get; set; }
            public string sottotitolo { get; set; }
            public string dataOkCopertina { get; set; }
            public string dataOkTesto { get; set; }
            public string dataOkLaboratorio { get; set; }
            public string dataOkPubblicazione { get; set; }
            public string linkProject { get; set; }
            public string codiceSocieta { get; set; }
            public Copertina[] copertine { get; set; }
            public Asset[] copertine_promo { get; set; }
            public Autore[] autori { get; set; }
            public Workflow workFlow { get; set; }
            public Asset[] assets { get; set; }
            public Asset estrattoPdf { get; set; }

            [JsonIgnore]
            public string KOMessage { get; set; }

            [JsonIgnore]
            public string Guid { get; set; }

            [JsonIgnore]
            public bool ToRetry { get; set; }

            [JsonIgnore]
            public string BusinessUnit { get; set; }
        }

        public class Workflow
        {
            public string elemento { get; set; }
            public string stato { get; set; }
            public string dataStato { get; set; }
            public string coloreStato { get; set; }

            public override string ToString()
            {
                return String.Format("elemento \"{3}\" stato \"{0}\", dataStato \"{1}\", coloreStato \"{2}\"", stato, dataStato, coloreStato, elemento);
            }
        }

        public class Copertina
        {
            public string id { get; set; }
            public string tipo { get; set; }
            public string link_immagine { get; set; }
        }

        public class Autore
        {
            public string id { get; set; }
            public string nome { get; set; }
            public string cognome { get; set; }
            public string bibliografia { get; set; }
            public string url { get; set; }
            public string dataCaricamento { get; set; }
        }

        public class Asset
        {
            public string estensione { get; set; }
            public string nomefile { get; set; }
            public string link_asset { get; set; }
            public long dimensione { get; set; }
            public string userUpload { get; set; }
            public string dataCaricamento { get; set; }
        }

        public enum EnumCopertinaTipo
        {
            BIG,
            THUMB, //small
            NORMAL //medium
        }
    }
}
