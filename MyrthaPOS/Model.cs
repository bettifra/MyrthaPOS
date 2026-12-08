using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace MyrthaPOS;
internal sealed class PosData
{
    public PosDescription Description {get;set;}=new();
    public Dictionary<string,string> Fields {get;set;} = new(StringComparer.OrdinalIgnoreCase);
    public const int MaxSubs=9;
    public int SubCount {get;set;}
    public string ProjectId {get;set;}="";
    public int? BaseRevision {get;set;}
    public List<PosRevision> RevisionHistory {get;set;}=new();
    public PosData Clone(bool copyImageBytes=true)=>new(){Description=Description.Copy(copyImageBytes),Fields=new(Fields,StringComparer.OrdinalIgnoreCase),SubCount=SubCount,ProjectId=ProjectId,BaseRevision=BaseRevision,RevisionHistory=RevisionHistory.Select(r=>new PosRevision{Number=r.Number,Date=r.Date,Description=r.Description,WordFile=r.WordFile,DataFile=r.DataFile,GeneratedAt=r.GeneratedAt,Version=r.Version,BaseRevision=r.BaseRevision}).ToList(),CspEqualsCse=CspEqualsCse,Subs=(string[])Subs.Clone(),Workers=CopyRows(Workers),Chemicals=CopyRows(Chemicals),Jobs=CopyRows(Jobs),Personnel=CopyRows(Personnel),PersonnelMigrated=PersonnelMigrated,CustomRoles=CustomRoles==null?null:new List<string>(CustomRoles),MigrationNotes=new(MigrationNotes),DT=CopyRows(DT),CC=CopyRows(CC),SubDirectory=CopyRows(SubDirectory)};
    static List<string[]> CopyRows(List<string[]> rows)=>rows.Select(r=>(string[])r.Clone()).ToList();
    static readonly JsonSerializerOptions SaveOptions=new(){WriteIndented=false};
    public PosData CatalogBaseline()=>new(){Chemicals=Chemicals.Select(r=>(string[])r.Clone()).ToList(),Jobs=Jobs.Select(r=>(string[])r.Clone()).ToList(),SubDirectory=SubDirectory.Select(r=>(string[])r.Clone()).ToList()};
    public bool CspEqualsCse {get;set;} // Assente nei vecchi archivi: false per default.
    public string[] Subs {get;set;} = new string[MaxSubs];
    public List<string[]> Workers {get;set;} = new();
    public List<string[]> Chemicals {get;set;} = new();
    public List<string[]> Jobs {get;set;} = new();
    public List<string[]> Personnel {get;set;} = new(); // Nome, telefono, email, ID stabile
    public bool PersonnelMigrated {get;set;}
    public List<string>? CustomRoles {get;set;} // null: archivio precedente al FIX 2
    public List<string> MigrationNotes {get;set;}=new();
    public List<string[]> DT {get;set;} = new();
    public List<string[]> CC {get;set;} = new();
    public List<string[]> SubDirectory {get;set;} = new();
    public static readonly string[] Keys = "NOME_CANTIERE VIA_CANTIERE CITTA_CANTIERE DATA REVISIONE NOME_DT TEL_DT EMAIL_DT NOME_CC TEL_CC EMAIL_CC COMMITTENTE RUP_RL IND_RUP_RL TEL_RUP_RL EMAIL_RUP_RL CSP IVA_CSP IND_CSP EMAIL_CSP TEL_CSP CSE IVA_CSE IND_CSE EMAIL_CSE TEL_CSE EURO_LAV EURO_SIC I_LAV GG_LAV F_LAV MAX_LAV REV_DESC".Split(' ');
    public static readonly string[] SubKeys = "SUB IND_SUB CITTA_SUB T_SUB E_SUB IVA_SUB DL_SUB RSPP_SUB MC_SUB RLS_SUB".Split(' ');
    public static bool Yes(string? s) => (s??"").Trim().ToUpperInvariant() is "1" or "-1" or "TRUE" or "VERO" or "SI" or "SÌ" or "X";
    public static int Number(string? s) => int.TryParse(s,out var i)?i:0;
    public static string Cell(string[] row,int i) => i<row.Length ? row[i]??"" : "";
    public static PosData Empty() {var p=new PosData(); foreach(var k in Keys)p.Fields[k]=""; p.Fields["DATA"]=DateTime.Today.ToString("dd/MM/yyyy");p.Fields["REVISIONE"]="01";p.Fields["REV_DESC"]="Prima emissione";return p;}
    public string Get(string k)=> Fields.TryGetValue(k,out var v)?v??"":"";
    public void Save(string file) {Directory.CreateDirectory(Path.GetDirectoryName(file)!); string tmp=file+".tmp";using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(stream,this,SaveOptions);File.Move(tmp,file,true);}
    public static PosData Load(string file){using var stream=File.OpenRead(file);return JsonSerializer.Deserialize<PosData>(stream)??throw new InvalidDataException("Archivio non valido.");}
    public void Lookup(){
        if(!PersonnelMigrated){foreach(var (key,rows) in new[]{("DT",DT),("CC",CC)}){var r=rows.FirstOrDefault(x=>string.Equals(Cell(x,0),Get("NOME_"+key),StringComparison.OrdinalIgnoreCase));if(r!=null){Fields["TEL_"+key]=Cell(r,1);Fields["EMAIL_"+key]=Cell(r,2);}}return;}
        foreach(var key in new[]{"DT","CC"}){
            var matches=Workers.Where(x=>Yes(Cell(x,2))&&PersonnelRules.Group(Cell(x,1))==key).ToList();
            var w=matches.Count==1?matches[0]:null;var r=w==null?null:Personnel.FirstOrDefault(x=>Cell(x,3)==Cell(w,4));
            Fields["NOME_"+key]=w==null?"":Cell(w,0);Fields["TEL_"+key]=r==null?"":Cell(r,1);Fields["EMAIL_"+key]=r==null?"":Cell(r,2);
        }
    }
}
internal sealed class Layout
{
    public string Root {get;}
    public string Templates=>Folder("Template","01_Template");
    public string Sheets=>Folder("Schede_lavorazione","02_Schede_lavorazione");
    public string Output=>Folder("POS_generati","03_POS_generati");
    public string State=>Path.Combine(Root,"Dati","archivio.json");
    public Layout(string root){Root=root;}
    private string Folder(string modern,string legacy){var m=Path.Combine(Root,modern);var l=Path.Combine(Root,legacy);return Directory.Exists(m)?m:Directory.Exists(l)?l:m;}
    public void Ensure(){foreach(var p in new[]{Templates,Sheets,Output,Path.GetDirectoryName(State)!})Directory.CreateDirectory(p);}
    public string SheetPath(string filename){if(string.IsNullOrWhiteSpace(filename)||Path.GetFileName(filename)!=filename||!filename.EndsWith(".docx",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Nome scheda non valido: "+filename);return Path.Combine(Sheets,filename);}
}
internal static class ExcelImport
{
    private static readonly XNamespace X="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
    public static PosData Read(string filename){
        using var z=ZipFile.OpenRead(filename);
        XDocument Doc(string path){using var s=(z.GetEntry(path)??throw new InvalidDataException("Manca "+path)).Open();return XDocument.Load(s);}
        var strings=z.GetEntry("xl/sharedStrings.xml")==null?new List<string>():Doc("xl/sharedStrings.xml").Descendants(X+"si").Select(e=>string.Concat(e.Descendants(X+"t").Select(t=>t.Value))).ToList();
        var links=Doc("xl/_rels/workbook.xml.rels").Descendants(P+"Relationship").ToDictionary(e=>(string)e.Attribute("Id")!,e=>(string)e.Attribute("Target")!);
        var sheets=Doc("xl/workbook.xml").Descendants(X+"sheet").ToDictionary(e=>(string)e.Attribute("name")!,e=>links[(string)e.Attribute(R+"id")!],StringComparer.OrdinalIgnoreCase);
        Dictionary<string,string> ReadSheet(string name,HashSet<string>? numericCells=null){if(!sheets.TryGetValue(name,out var target))throw new InvalidDataException("Foglio mancante: "+name);var path=target.StartsWith('/')?target.TrimStart('/'):(target.StartsWith("xl/")?target:"xl/"+target);return Doc(path).Descendants(X+"c").Where(c=>c.Attribute("r")!=null).ToDictionary(c=>(string)c.Attribute("r")!,c=>{var t=(string?)c.Attribute("t");var v=(string?)c.Element(X+"v")??"";if((t==null||t=="n")&&v.Length>0)numericCells?.Add((string)c.Attribute("r")!);if(t=="s"&&int.TryParse(v,out int n))return strings[n];if(t=="inlineStr")return string.Concat(c.Descendants(X+"t").Select(x=>x.Value));return t=="e"?"":v;},StringComparer.OrdinalIgnoreCase);}
        string Get(Dictionary<string,string> d,string cell)=>d.TryGetValue(cell,out var v)?v:"";
        List<string[]> Rows(string name,int columns,int required=0){var d=ReadSheet(name);var max=d.Keys.Select(k=>int.TryParse(new string(k.Where(char.IsDigit).ToArray()),out int n)?n:0).DefaultIfEmpty(1).Max();if(max>100000)throw new InvalidDataException("Foglio troppo esteso: "+name);var result=new List<string[]>();for(int i=2;i<=max;i++){var r=Enumerable.Range(0,columns).Select(j=>Get(d,((char)('A'+j)).ToString()+i)).ToArray();if(!string.IsNullOrWhiteSpace(r[required]))result.Add(r);}return result;}
        var data=PosData.Empty();var numericSiteCells=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var site=ReadSheet("Dati_Cantiere",numericSiteCells);for(int i=2;i<=33;i++){var key=Get(site,"A"+i);if(!PosData.Keys.Contains(key))continue;var v=Get(site,"B"+i);if(new[]{"DATA","I_LAV","F_LAV"}.Contains(key)&&double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out double date)&&date>0&&date<2958466)v=DateTime.FromOADate(date).ToString("dd/MM/yyyy");// Excel memorizza le celle numeriche in formato invariant: non scambiare i decimali per migliaia.
            if((key=="EURO_LAV"||key=="EURO_SIC")&&numericSiteCells.Contains("B"+i)&&decimal.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var amount)){
                var it=CultureInfo.GetCultureInfo("it-IT");
                v=amount==decimal.Truncate(amount)&&amount>=0?amount.ToString("N0",it):amount.ToString("0.############################",it);
            }
            data.Fields[key]=v;}
        var sub=ReadSheet("Dati_Sub");data.Subs=Enumerable.Range(2,4).Select(i=>Get(sub,"B"+i)).Concat(Enumerable.Repeat("",PosData.MaxSubs-4)).ToArray();data.SubCount=int.TryParse(Get(sub,"B1"),out var n)?Math.Clamp(n,0,4):data.Subs.Count(s=>!string.IsNullOrWhiteSpace(s));
        data.Workers=Rows("Dati_Lavoratori",4);data.Chemicals=Rows("Dati_Chimici",4);data.Jobs=Rows("Schede",4,1);data.DT=Rows("Rubrica_DT",3);data.CC=Rows("Rubrica_CC",3);data.SubDirectory=Rows("Rubrica_SUB",10);
        PersonnelRules.Migrate(data);data.Lookup();return data;
    }
}
