using System.Globalization;
using System.Text.RegularExpressions;
namespace MyrthaPOS;
internal sealed record PosIssue(string Page,string Key,string Message);
internal static class PosValidation
{
    public static readonly Dictionary<string,string> Required=new(){
        ["NOME_CANTIERE"]="Nome cantiere",["VIA_CANTIERE"]="Via / indirizzo",["CITTA_CANTIERE"]="CAP e città",["DATA"]="Data POS",["REVISIONE"]="Revisione",["REV_DESC"]="Descrizione revisione",
        ["NOME_DT"]="Direttore tecnico di cantiere",["TEL_DT"]="Telefono DT",["EMAIL_DT"]="Email DT",["NOME_CC"]="Capocantiere",["TEL_CC"]="Telefono CC",["EMAIL_CC"]="Email CC",
        ["COMMITTENTE"]="Committente",["RUP_RL"]="RUP / Resp. Lav.",["CSP"]="Nominativo CSP",["CSE"]="Nominativo CSE",
        ["EURO_LAV"]="Importo lavori",["EURO_SIC"]="Oneri sicurezza",["I_LAV"]="Inizio lavori",["F_LAV"]="Fine lavori",["GG_LAV"]="Durata presunta (gg)",["MAX_LAV"]="Num. max lavoratori"};
    public static bool Date(string text,out DateTime date)=>DateTime.TryParseExact(text.Trim(),new[]{"d/M/yyyy","dd/MM/yyyy","yyyy-MM-dd"},CultureInfo.GetCultureInfo("it-IT"),DateTimeStyles.None,out date)&&date.Year>=1900&&date.Year<=9998;
    static bool Money(string s,out decimal value){value=0;s=s.Trim();return Regex.IsMatch(s,@"^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)$")&&decimal.TryParse(s.Replace(".",""),NumberStyles.None,CultureInfo.InvariantCulture,out value);}
    public static List<PosIssue> Check(PosData p){var errors=new List<PosIssue>();
        void Site(string k,string m)=>errors.Add(new("Dati_Cantiere",k,m));
        void Worker(string m)=>errors.Add(new("Dati_Lavoratori","",m));
        foreach(var kv in Required)if(string.IsNullOrWhiteSpace(p.Get(kv.Key)))Site(kv.Key,kv.Value+": campo obbligatorio mancante.");
        foreach(string key in new[]{"DATA","I_LAV","F_LAV"})if(p.Get(key).Trim().Length>0&&!Date(p.Get(key),out _))Site(key,Required[key]+": data non valida (gg/mm/aaaa).");
        if(Date(p.Get("I_LAV"),out var first)&&Date(p.Get("F_LAV"),out var last)&&last<=first)Site("F_LAV","Fine lavori: deve essere successiva all'inizio.");
        if(p.Get("REVISIONE").Trim().Length>0&&!PosArchive.TryRevision(p.Get("REVISIONE"),out _))Site("REVISIONE","Revisione: inserisci un numero da 0 a 999999.");
        foreach(var k in new[]{"GG_LAV","MAX_LAV"})if(p.Get(k).Trim().Length>0&&(!int.TryParse(p.Get(k),NumberStyles.None,CultureInfo.InvariantCulture,out int n)||n<=0))Site(k,Required[k]+": inserisci un intero maggiore di zero.");
        foreach(var (key,label) in new[]{("TEL_RUP_RL","Telefono RUP/RL"),("TEL_CSP","Telefono CSP"),("TEL_CSE","Telefono CSE")})if(p.Get(key).Any(c=>c<'0'||c>'9'))Site(key,label+": sono ammesse solo cifre.");
        bool workOk=Money(p.Get("EURO_LAV"),out var work),safetyOk=Money(p.Get("EURO_SIC"),out var safety);
        if(p.Get("EURO_LAV").Trim().Length>0&&(!workOk||work<=0))Site("EURO_LAV","Importo lavori: inserisci un intero maggiore di zero.");
        if(p.Get("EURO_SIC").Trim().Length>0&&!safetyOk)Site("EURO_SIC","Oneri sicurezza: inserisci un intero non negativo.");
        if(workOk&&safetyOk&&safety>work)Site("EURO_SIC","Gli oneri sicurezza non possono superare l'importo lavori.");
        if(p.CspEqualsCse)foreach(var pair in new[]{("CSP","CSE"),("IVA_CSP","IVA_CSE"),("IND_CSP","IND_CSE"),("EMAIL_CSP","EMAIL_CSE"),("TEL_CSP","TEL_CSE")})if(p.Get(pair.Item1)!=p.Get(pair.Item2))Site(pair.Item2,"CSP = CSE: dati non sincronizzati.");
        var present=p.Workers.Where(w=>PosData.Yes(PosData.Cell(w,2))).ToList();
        foreach(var (group,label) in new[]{("DT","direttore tecnico di cantiere"),("CC","capocantiere")}){var matches=present.Where(w=>PersonnelRules.Group(PosData.Cell(w,1))==group).ToList();if(matches.Count!=1)Worker("Seleziona esattamente un "+label+" presente.");else if(!PosData.Cell(matches[0],0).Equals(p.Get("NOME_"+group),StringComparison.OrdinalIgnoreCase))Worker("Il "+label+" presente non coincide con l'anagrafica Cantiere.");}
        if(!present.Any(w=>PersonnelRules.Emergency(PosData.Cell(w,1))&&PosData.Yes(PosData.Cell(w,3))))Worker("Seleziona almeno un addetto alle emergenze presente.");
        var options=PersonnelRules.Options(p,p.Workers.Select(w=>PosData.Cell(w,1))).ToHashSet(StringComparer.OrdinalIgnoreCase);var ids=p.Personnel.Select(r=>PosData.Cell(r,3)).Where(id=>id.Length>0).ToHashSet(StringComparer.Ordinal);
        foreach(var w in present){string role=PosData.Cell(w,1);if(!options.Contains(role))Worker("Mansione non valida: "+PosData.Cell(w,0));if(PersonnelRules.Emergency(role)!=PosData.Yes(PosData.Cell(w,3)))Worker("Incarico emergenze non coerente: "+PosData.Cell(w,0));if(!ids.Contains(PosData.Cell(w,4)))Worker("Anagrafica personale mancante: "+PosData.Cell(w,0));}
        if(p.SubCount<0||p.SubCount>PosData.MaxSubs)errors.Add(new("Dati_Sub","","Numero subappaltatori non valido."));
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<Math.Clamp(p.SubCount,0,PosData.MaxSubs);i++){
            string name=p.Subs.ElementAtOrDefault(i)??"";if(string.IsNullOrWhiteSpace(name)){errors.Add(new("Dati_Sub","","Seleziona il subappaltatore "+(i+1)+"."));continue;}
            if(!used.Add(name))errors.Add(new("Dati_Sub","","Subappaltatore duplicato: "+name));
            if(!p.SubDirectory.Any(x=>PosData.Cell(x,0).Equals(name,StringComparison.OrdinalIgnoreCase)))errors.Add(new("Dati_Sub","","Subappaltatore assente dalla rubrica: "+name));
        }
        if(!p.Jobs.Any(j=>PosData.Yes(PosData.Cell(j,0))&&!string.IsNullOrWhiteSpace(PosData.Cell(j,1))))errors.Add(new("Schede","","Seleziona almeno una scheda di lavorazione."));
        errors.AddRange(DescriptionRules.Check(p));
        return errors;
    }
}
