using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MyrthaPOS;
internal sealed class PosRevision
{
    public int Number {get;set;}
    public string Date {get;set;}="";
    public string Description {get;set;}="";
    public string WordFile {get;set;}="";
    public string DataFile {get;set;}="";
    public DateTime GeneratedAt {get;set;}
    public string Version {get;set;}="0.8";
    public int? BaseRevision {get;set;}
    public string Display=>Number.ToString("D2",CultureInfo.InvariantCulture);
}
internal sealed class PosProject
{
    public string Id {get;set;}="";
    public int Index {get;set;}
    public string Name {get;set;}="";
    public string Address {get;set;}="";
    public List<PosRevision> Revisions {get;set;}=new();
}
internal sealed record ArchivedProject(string Folder,PosProject Project);
internal static class PosArchive
{
    const string Manifest="cantiere.json";
    static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
    public static bool TryRevision(string text,out int value)=>int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value)&&value>=0&&value<=999999;
    public static string Address(PosData p)=>string.Join(", ",new[]{p.Get("VIA_CANTIERE"),p.Get("CITTA_CANTIERE")}.Where(s=>!string.IsNullOrWhiteSpace(s)));
    public static string SafeName(string name){
        string s=new string(name.Trim().Select(c=>c<32||"<>:\"/\\|?*".Contains(c)?'_':c).ToArray());
        s=Regex.Replace(s,@"\s+"," ").Trim(' ','.');
        if(s.Length>90)s=s[..90].TrimEnd(' ','.');
        if(s.Length==0)throw new InvalidDataException("Nome cantiere non valido per l'archivio.");return s;
    }
    public static string FileIn(string folder,string name){if(string.IsNullOrWhiteSpace(name)||Path.GetFileName(name)!=name||name is "." or "..")throw new InvalidDataException("Nome file di archivio non valido.");return Path.Combine(folder,name);}
    static PosProject ReadManifest(string file){
        var p=JsonSerializer.Deserialize<PosProject>(File.ReadAllText(file))??throw new InvalidDataException("Indice non valido: "+file);
        if(!Guid.TryParse(p.Id,out _)||p.Index<1||p.Revisions.Count==0||p.Revisions.Any(r=>r.Number<0)||p.Revisions.Select(r=>r.Number).Distinct().Count()!=p.Revisions.Count)throw new InvalidDataException("Indice cantiere non valido: "+file);
        p.Revisions=p.Revisions.OrderBy(r=>r.Number).ToList();return p;
    }
    public static List<ArchivedProject> Scan(Layout layout){
        Directory.CreateDirectory(layout.Output);var result=new List<ArchivedProject>();
        foreach(var folder in Directory.EnumerateDirectories(layout.Output)){
            if(Path.GetFileName(folder).StartsWith(".myrtha-",StringComparison.OrdinalIgnoreCase))continue;
            string file=Path.Combine(folder,Manifest);if(File.Exists(file))result.Add(new(folder,ReadManifest(file)));
        }
        if(result.Select(x=>x.Project.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=result.Count)throw new InvalidDataException("Identificativo cantiere duplicato nell'archivio. Verifica le cartelle copiate.");
        return result.OrderBy(x=>x.Project.Index).ToList();
    }
    public static PosData ReadData(ArchivedProject entry,PosRevision revision){
        var data=PosData.Load(FileIn(entry.Folder,revision.DataFile));
        if(data.ProjectId!=entry.Project.Id||!TryRevision(data.Get("REVISIONE"),out int n)||n!=revision.Number)throw new InvalidDataException("File dati non coerente con la revisione selezionata.");return data;
    }
    public static string Generate(PosData data,Layout layout){
        var validation=PosValidation.Check(data);validation.AddRange(DescriptionRules.CheckMedia(data));if(validation.Count>0)throw new InvalidDataException(string.Join("\n",validation.Select(x=>x.Message)));
        Directory.CreateDirectory(layout.Output);
        using var guard=new FileStream(Path.Combine(layout.Output,".myrtha-archive.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var existing=Scan(layout);var entry=existing.SingleOrDefault(x=>x.Project.Id==data.ProjectId);
        if(!string.IsNullOrEmpty(data.ProjectId)&&entry==null)throw new InvalidDataException("Cantiere archiviato non trovato. Ripristina la cartella originale o avvia un nuovo cantiere.");
        if(!TryRevision(data.Get("REVISIONE"),out int number))throw new InvalidDataException("Numero revisione non valido (0-999999).");
        if(string.IsNullOrWhiteSpace(data.Get("REV_DESC")))throw new InvalidDataException("Inserisci la descrizione della revisione.");
        if(!DateTime.TryParseExact(data.Get("DATA"),"dd/MM/yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out var issueDate))throw new InvalidDataException("Data POS non valida.");
        string name=data.Get("NOME_CANTIERE").Trim();string safe=SafeName(name);
        var project=entry?.Project??new PosProject{Id=Guid.NewGuid().ToString("D"),Index=existing.Select(x=>x.Project.Index).DefaultIfEmpty(0).Max()+1};
        if(project.Revisions.Count>0&&number<=project.Revisions.Max(x=>x.Number))throw new InvalidDataException("La revisione deve essere successiva all'ultima archiviata.");
        if(project.Revisions.Count>0&&DateTime.TryParseExact(project.Revisions.Last().Date,"dd/MM/yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out var previousDate)&&issueDate<previousDate)throw new InvalidDataException("La data della revisione non può precedere quella dell’ultima revisione archiviata.");
        string folder=entry?.Folder??Path.Combine(layout.Output,project.Index.ToString("D2")+"_"+safe);
        while(entry==null&&Directory.Exists(folder)){project.Index++;folder=Path.Combine(layout.Output,project.Index.ToString("D2")+"_"+safe);}
        var r=new PosRevision{Number=number,Date=data.Get("DATA"),Description=data.Get("REV_DESC"),GeneratedAt=DateTime.Now,BaseRevision=data.BaseRevision,Version="0.9"};
        r.WordFile="POS_"+safe+"_rev."+r.Display+".docx";r.DataFile="Dati_"+safe+"_rev."+r.Display+".json";
        project.Name=name;project.Address=Address(data);project.Revisions.Add(r);
        var snapshot=data.Clone(false);snapshot.ProjectId=project.Id;snapshot.Fields["REVISIONE"]=r.Display;snapshot.Fields["DATA"]=r.Date;snapshot.RevisionHistory=project.Revisions.ToList();snapshot.Lookup();
        string staging=Path.Combine(layout.Output,".myrtha-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
        string finalWord=FileIn(folder,r.WordFile),finalData=FileIn(folder,r.DataFile);bool wordMoved=false,dataMoved=false;
        try{
            WordEngine.Generate(snapshot,layout,FileIn(staging,r.WordFile),project.Revisions);
            snapshot.Save(FileIn(staging,r.DataFile));File.WriteAllText(Path.Combine(staging,Manifest),JsonSerializer.Serialize(project,Options));
            if(entry==null){Directory.Move(staging,folder);}
            else{
                if(File.Exists(finalWord)||File.Exists(finalData))throw new IOException("Esiste già un file con questo numero di revisione. Nessun file è stato sovrascritto.");
                File.Move(FileIn(staging,r.WordFile),finalWord);wordMoved=true;
                File.Move(FileIn(staging,r.DataFile),finalData);dataMoved=true;
                File.Move(Path.Combine(staging,Manifest),Path.Combine(folder,Manifest),true);
            }
            // Il chiamante adotta l'identificativo soltanto dopo l'archiviazione riuscita.
            data.ProjectId=project.Id;data.Fields["REVISIONE"]=r.Display;data.BaseRevision=number;data.RevisionHistory=project.Revisions.ToList();
            return finalWord;
        }catch{if(wordMoved)File.Delete(finalWord);if(dataMoved)File.Delete(finalData);throw;}
        finally{try{if(Directory.Exists(staging))Directory.Delete(staging,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
// Rubriche correnti separate dalle fotografie di cantiere. Le selezioni sono locali al POS.
internal static class PosCatalog
{
    public static string PathFor(Layout l)=>Path.Combine(Path.GetDirectoryName(l.State)!,"rubriche_generali.json");
    static IEnumerable<(List<string[]> General,List<string[]> Work,List<string[]> Before,int Key,int[] Local)> Sets(PosData g,PosData w,PosData b){
        yield return(g.Chemicals,w.Chemicals,b.Chemicals,0,new[]{3});yield return(g.Jobs,w.Jobs,b.Jobs,1,new[]{0,2});
        yield return(g.SubDirectory,w.SubDirectory,b.SubDirectory,0,Array.Empty<int>());
    }
    static string Key(string[] a,int i)=>PosData.Cell(a,i).Trim();
    static string[] Strip(string[] a,int[] local,bool comparison=false){var b=(string[])a.Clone();foreach(int i in local)if(i<b.Length&&(comparison||!(local.Length==2&&local[0]==0&&i==2)))b[i]="0";return b;}
    static bool Same(string[] a,string[] b,int[] local){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(!local.Contains(i)&&!string.Equals(a[i],b[i],StringComparison.Ordinal))return false;return true;}
    static Dictionary<string,string[]> Index(IEnumerable<string[]> rows,int key)=>rows.Where(x=>Key(x,key).Length>0).GroupBy(x=>Key(x,key),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
    public static PosData From(PosData p){PersonnelRules.Migrate(p);var g=PosData.Empty();g.PersonnelMigrated=true;g.Personnel=p.Personnel.Select(x=>(string[])x.Clone()).ToList();PersonnelRules.EnsureRoles(p);g.CustomRoles=new List<string>(p.CustomRoles!);g.Fields.Clear();foreach(var (general,work,_,key,local) in Sets(g,p,p))foreach(var row in work.Where(x=>Key(x,key).Length>0))general.Add(Strip(row,local));return g;}
    public static bool ApplyEdits(PosData global,PosData work,PosData before){
        bool changed=false;
        foreach(var (general,rows,old,key,local) in Sets(global,work,before)){
            var currentKeys=Index(rows,key);var previousRows=Index(old,key);
            foreach(var prev in old.Where(x=>Key(x,key).Length>0)){
                string k=Key(prev,key);if(currentKeys.ContainsKey(k))continue;
                int i=general.FindIndex(x=>Key(x,key).Equals(k,StringComparison.OrdinalIgnoreCase));if(i>=0&&Same(general[i],prev,local)){general.RemoveAt(i);changed=true;}
            }
            foreach(var row in rows.Where(x=>Key(x,key).Length>0)){
                string k=Key(row,key);previousRows.TryGetValue(k,out var prev);if(prev!=null&&Same(row,prev,local))continue;
                int i=general.FindIndex(x=>Key(x,key).Equals(k,StringComparison.OrdinalIgnoreCase));if(i<0)general.Add(Strip(row,local));else general[i]=Strip(row,local);changed=true;
            }
        }
        return changed;
    }
    public static PosData ForNew(PosData work,PosData global){
        var result=PosData.Empty();result.CustomRoles=new List<string>(global.CustomRoles??new List<string>());result.PersonnelMigrated=true;PersonnelRules.MergeWorkers(result,global.Personnel);
        foreach(var (general,rows,old,key,local) in Sets(global,result,work)){
            var previousRows=Index(old,key);foreach(var entry in general){var row=(string[])entry.Clone();previousRows.TryGetValue(Key(row,key),out var prior);if(ReferenceEquals(rows,result.Chemicals)){if(row.Length>3)row[3]="0";}else if(prior!=null)foreach(int i in local)if(i<row.Length)row[i]=PosData.Cell(prior,i);rows.Add(row);}
        }
        return result;
    }
    public static PosData ForRevision(PosData historic,PosData global){
        var result=historic.Clone();PersonnelRules.Migrate(result);PersonnelRules.EnsureRoles(result);
        result.Workers.RemoveAll(x=>!PosData.Yes(PosData.Cell(x,2))&&!global.Personnel.Any(person=>PosData.Cell(person,3)==PosData.Cell(x,4)));
        result.Personnel.RemoveAll(x=>!result.Workers.Any(w=>PosData.Cell(w,4)==PosData.Cell(x,3)&&PosData.Yes(PosData.Cell(w,2))));
        PersonnelRules.MergeWorkers(result,global.Personnel);
        foreach(var w in result.Workers.Where(x=>!PosData.Yes(PosData.Cell(x,2)))){var person=result.Personnel.FirstOrDefault(x=>PosData.Cell(x,3)==PosData.Cell(w,4));if(person!=null)w[0]=person[0];}
        foreach(var (general,work,_,key,local) in Sets(global,result,result)){
            // Mantiene i dati storici effettivamente utilizzati; le voci non utilizzate seguono il catalogo corrente.
            bool WasUsed(string[] row){
                if(ReferenceEquals(work,result.Workers))return PosData.Yes(PosData.Cell(row,2));
                if(ReferenceEquals(work,result.Chemicals))return PosData.Yes(PosData.Cell(row,3));
                if(ReferenceEquals(work,result.Jobs))return PosData.Yes(PosData.Cell(row,0));
                string k=Key(row,key);
                if(ReferenceEquals(work,result.DT))return k.Equals(result.Get("NOME_DT"),StringComparison.OrdinalIgnoreCase);
                if(ReferenceEquals(work,result.CC))return k.Equals(result.Get("NOME_CC"),StringComparison.OrdinalIgnoreCase);
                return result.Subs.Take(result.SubCount).Any(x=>string.Equals(x,k,StringComparison.OrdinalIgnoreCase));
            }
            work.RemoveAll(row=>!WasUsed(row));
            var known=work.Select(x=>Key(x,key)).ToHashSet(StringComparer.OrdinalIgnoreCase);foreach(var row in general){string k=Key(row,key);if(k.Length>0&&known.Add(k))work.Add(Strip(row,local));}
        }
        return result;
    }
}
