using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace MyrthaPOS;
internal static class PersonnelRules
{
    public static readonly string[] Roles={"Direttore tecnico di cantiere","Direttore tecnico di cantiere, addetto alle emergenze","Capocantiere, preposto","Capocantiere, preposto, addetto alle emergenze","Tecnico","Tecnico, addetto alle emergenze"};
    public const string EmergencySuffix=", addetto alle emergenze";
    public static string BaseRole(string role){role=role.Trim();return Emergency(role)?role[..^EmergencySuffix.Length].TrimEnd():role;}
    public static string Group(string role)=>BaseRole(role).StartsWith("Direttore tecnico",StringComparison.OrdinalIgnoreCase)?"DT":BaseRole(role).StartsWith("Capocantiere",StringComparison.OrdinalIgnoreCase)?"CC":"";
    public static bool Emergency(string role)=>role.Trim().EndsWith(EmergencySuffix,StringComparison.OrdinalIgnoreCase);
    public static string WithEmergency(string role,bool emergency)=>BaseRole(role)+(emergency?EmergencySuffix:"");
    public static string NormalizeBase(string name)=>Regex.Replace(name.Trim(),@"\s+"," ");
    public static bool ValidCustom(string name)=>name.Length>0&&!name.Contains("addetto alle emergenze",StringComparison.OrdinalIgnoreCase)&&!name.Contains("[[")&&!name.Contains("]]" )&&!name.Any(char.IsControl);
    public static string[] BaseRoles(PosData p)=>new[]{Roles[0],Roles[2],Roles[4]}.Concat(p.CustomRoles??new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public static void EnsureRoles(PosData p){if(p.CustomRoles!=null)return;p.CustomRoles=p.Workers.Select(w=>NormalizeBase(BaseRole(PosData.Cell(w,1)))).Where(ValidCustom).Where(r=>!new[]{Roles[0],Roles[2],Roles[4]}.Contains(r,StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();}
    public static string[] Options(PosData catalog,IEnumerable<string> historical)=>BaseRoles(catalog).Concat(historical.Select(BaseRole).Where(ValidCustom)).Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(r=>new[]{r,WithEmergency(r,true)}).ToArray();
    public static string Role(string group,bool emergency)=>Roles[(group=="DT"?0:group=="CC"?2:4)+(emergency?1:0)];
    public static string CleanName(string name)=>Regex.Replace(Regex.Replace(name.Trim(),@"^(?:(?:arch|sig|ing|geom|dott|rag|per\.?\s*ind)\.?\s+)+","",RegexOptions.IgnoreCase),@"\s+"," ").Trim();
    static string Id(string name)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name.Trim().ToUpperInvariant()))).Substring(0,32);
    public static void Migrate(PosData p){
        if(p.PersonnelMigrated)return;
        string[] Add(string name,string phone,string email){
            name=CleanName(name);phone=phone.Trim();email=email.Trim();
            var old=p.Personnel.FirstOrDefault(x=>PosData.Cell(x,0).Equals(name,StringComparison.OrdinalIgnoreCase));
            if(old==null){old=new[]{name,phone,email,Id(name)};p.Personnel.Add(old);}
            else {for(int i=1;i<=2;i++){string v=i==1?phone:email;if(old[i].Length==0)old[i]=v;else if(v.Length>0&&!old[i].Equals(v,StringComparison.OrdinalIgnoreCase)){string note="Recapiti discordanti per "+name+": verifica la rubrica (valori originali nel backup).";if(!p.MigrationNotes.Contains(note))p.MigrationNotes.Add(note);}}}return old;
        }
        // I recapiti della revisione storica sono la fotografia effettivamente utilizzata.
        if(p.ProjectId.Length>0)foreach(var key in new[]{"DT","CC"})if(!string.IsNullOrWhiteSpace(p.Get("NOME_"+key)))Add(p.Get("NOME_"+key),p.Get("TEL_"+key),p.Get("EMAIL_"+key));
        foreach(var row in p.DT.Concat(p.CC))if(!string.IsNullOrWhiteSpace(PosData.Cell(row,0)))Add(PosData.Cell(row,0),PosData.Cell(row,1),PosData.Cell(row,2));
        foreach(var key in new[]{"DT","CC"})if(!string.IsNullOrWhiteSpace(p.Get("NOME_"+key)))Add(p.Get("NOME_"+key),p.Get("TEL_"+key),p.Get("EMAIL_"+key));
        var workers=new List<string[]>();
        foreach(var w in p.Workers){string name=CleanName(PosData.Cell(w,0));if(name.Length==0)continue;var person=Add(name,"","");if(workers.Any(x=>x[4]==person[3])){p.MigrationNotes.Add("Nominativo ripetuto: "+name+". Verifica possibili omonimie nel backup.");person=new[]{name,"","",Id(name+"|"+workers.Count)};p.Personnel.Add(person);}string raw=PosData.Cell(w,1);string role=Roles.FirstOrDefault(x=>x.Equals(raw,StringComparison.OrdinalIgnoreCase))??(raw.Length==0?Role("",false):raw);if(YesEmergency(w,role))role=WithEmergency(role,true);workers.Add(new[]{name,role,PosData.Yes(PosData.Cell(w,2))?"1":"0",Emergency(role)?"1":"0",person[3]});}
        foreach(var person in p.Personnel)if(!workers.Any(x=>x[4]==person[3]))workers.Add(new[]{person[0],Role("",false),"0","0",person[3]});
        // Le nomine esistenti prevalgono sulla mansione; non annullare eventuali conflitti importati.
        foreach(var key in new[]{"DT","CC"}){var w=workers.FirstOrDefault(x=>x[0].Equals(CleanName(p.Get("NOME_"+key)),StringComparison.OrdinalIgnoreCase));if(w!=null){w[1]=Role(key,Emergency(w[1]));w[2]="1";w[3]=Emergency(w[1])?"1":"0";}}
        p.Workers=workers;p.PersonnelMigrated=true;
    }
    static bool YesEmergency(string[] w,string role)=>PosData.Yes(PosData.Cell(w,3))||Emergency(role);
    public static void MergeWorkers(PosData work, IEnumerable<string[]> people){
        var personnelIds=work.Personnel.Select(x=>PosData.Cell(x,3)).ToHashSet(StringComparer.Ordinal);var workerIds=work.Workers.Select(x=>PosData.Cell(x,4)).ToHashSet(StringComparer.Ordinal);
        foreach(var person in people){string id=PosData.Cell(person,3);if(id.Length==0)continue;if(personnelIds.Add(id))work.Personnel.Add((string[])person.Clone());if(workerIds.Add(id))work.Workers.Add(new[]{person[0],Role("",false),"0","0",id});}
    }
}
