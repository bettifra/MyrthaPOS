namespace MyrthaPOS;
internal static class SelfTests
{
    public static int Run(){var log=new List<string>();string path=Path.Combine(AppContext.BaseDirectory,"self-test.txt");try{
        void Require(bool ok,string name){if(!ok)throw new InvalidOperationException(name);log.Add("OK - "+name);}
        var old=PosData.Empty();old.DT.Add(new[]{"Arch. Mario Rossi","012345","m@example.com"});old.CC.Add(new[]{"Sig. Luca Bianchi","03456","l@example.com"});old.Workers.Add(new[]{"Mario Rossi","Direttore tecnico di cantiere","1","0"});old.Workers.Add(new[]{"Luca Bianchi","Capocantiere, preposto","1","1"});old.Workers.Add(new[]{"Anna Verdi","Tecnico","0","1"});old.Fields["NOME_DT"]="Arch. Mario Rossi";old.Fields["NOME_CC"]="Sig. Luca Bianchi";
        PersonnelRules.Migrate(old);Require(old.Personnel.Count==3&&old.Workers.Count==3,"Migrazione DT, CC e lavoratori senza duplicati");old.Lookup();Require(old.Get("NOME_DT")=="Mario Rossi"&&old.Get("TEL_DT")=="012345"&&old.Get("EMAIL_CC")=="l@example.com","Lookup recapiti Word con zeri iniziali");
        Require(old.Workers[1][1]==PersonnelRules.Roles[3]&&old.Workers[2][3]=="1","Incarico emergenze indipendente dalla presenza");Require(PersonnelRules.Group(PersonnelRules.Roles[1])=="DT"&&PersonnelRules.Group(PersonnelRules.Roles[3])=="CC","Esclusività dei due gruppi di mansioni");
        foreach(var group in new[]{"DT","CC",""})Require(PersonnelRules.Emergency(PersonnelRules.Role(group,true))&&!PersonnelRules.Emergency(PersonnelRules.Role(group,false)),"Mansione emergenze "+group);
        var global=PosCatalog.From(old);var historic=old.Clone();global.Personnel[0][1]="999";global.Personnel.Add(new[]{"Nuovo tecnico","","","new-id"});var next=PosCatalog.ForRevision(historic,global);next.Lookup();Require(next.Workers.Count==4&&next.Get("TEL_DT")=="012345","Revisione: recupero storico e aggiunta nuovo lavoratore");Require(historic.Workers.Count==3&&global.Personnel[0][1]=="999","Nessuna alterazione dei dati storici o catalogo");
        var empty=PosCatalog.ForNew(next,global);Require(empty.Workers.Count==4&&empty.Workers.All(w=>!PosData.Yes(PosData.Cell(w,2))),"Nuovo POS: presenze da selezionare");
        string tmp=Path.Combine(Path.GetTempPath(),"myrthapos-test-"+Guid.NewGuid().ToString("N"));try{Directory.CreateDirectory(tmp);string f=Path.Combine(tmp,"data.json");next.Save(f);var roundtrip=PosData.Load(f);Require(roundtrip.PersonnelMigrated&&roundtrip.Workers[0][4]==next.Workers[0][4],"JSON: identificativi stabili dopo salvataggio");}finally{Directory.Delete(tmp,true);}
        // FIX 2: catalogo mansioni e validazione obbligatoria.
        Require(PersonnelRules.WithEmergency("Muratore",true)=="Muratore, addetto alle emergenze"&&PersonnelRules.WithEmergency("Muratore, addetto alle emergenze",false)=="Muratore","Mansione personalizzata: conversione bidirezionale");
        var legacy=PosData.Empty();legacy.Workers.Add(new[]{"Muratore prova","Muratore","1","1"});PersonnelRules.Migrate(legacy);Require(legacy.Workers[0][1]=="Muratore, addetto alle emergenze","Migrazione: mansione personalizzata preservata con emergenze");
        PersonnelRules.EnsureRoles(legacy);Require(legacy.CustomRoles!.Contains("Muratore"),"Catalogo mansioni: migrazione delle voci esistenti");
        var custom=PosCatalog.From(old);custom.CustomRoles=new List<string>{"Muratore"};Require(PersonnelRules.Options(custom,Array.Empty<string>()).Length==8,"Catalogo: due voci per ogni nuova mansione");
        var newSite=PosCatalog.ForNew(old,custom);Require(newSite.CustomRoles!.Contains("Muratore"),"Catalogo disponibile nel nuovo POS");
        var valid=old.Clone();foreach(var key in PosValidation.Required.Keys)valid.Fields[key]="Dati prova";
        valid.Fields["DATA"]="07/12/2026";valid.Fields["REVISIONE"]="01";valid.Fields["I_LAV"]="08/12/2026";valid.Fields["F_LAV"]="09/12/2026";valid.Fields["GG_LAV"]="1";valid.Fields["MAX_LAV"]="3";valid.Fields["EURO_LAV"]="1.000";valid.Fields["EURO_SIC"]="0";
        valid.Lookup();valid.Jobs.Add(new[]{"1","prova.docx","1","Prova"});Require(PosValidation.Check(valid).Count==0,"POS completo, senza subappaltatori o chimici e con oneri zero");
        foreach(var key in PosValidation.Required.Keys){var missing=valid.Clone();missing.Fields[key]=" ";Require(PosValidation.Check(missing).Any(x=>x.Key==key),"Campo obbligatorio: "+key);}
        var dates=valid.Clone();dates.Fields["F_LAV"]=dates.Get("I_LAV");Require(PosValidation.Check(dates).Any(x=>x.Key=="F_LAV"),"Fine lavori strettamente successiva");
        var costs=valid.Clone();costs.Fields["EURO_SIC"]="1.001";Require(PosValidation.Check(costs).Any(x=>x.Key=="EURO_SIC"),"Oneri superiori all'importo bloccati");costs.Fields["EURO_SIC"]="2,50";Require(PosValidation.Check(costs).Any(x=>x.Key=="EURO_SIC"),"Oneri decimali bloccati");
        var absent=valid.Clone();absent.Workers[1][1]=PersonnelRules.Roles[2];absent.Workers[1][3]="0";Require(PosValidation.Check(absent).Any(x=>x.Message.Contains("addetto alle emergenze presente")),"Emergenze: un addetto non presente non basta");
        var noLeader=valid.Clone();noLeader.Workers[0][2]="0";Require(PosValidation.Check(noLeader).Any(x=>x.Message.Contains("direttore tecnico di cantiere presente")),"DT presente obbligatorio");
        var noChief=valid.Clone();noChief.Workers[1][2]="0";Require(PosValidation.Check(noChief).Any(x=>x.Message.Contains("capocantiere presente")),"CC presente obbligatorio");
        var noJob=valid.Clone();noJob.Jobs.Clear();Require(PosValidation.Check(noJob).Any(x=>x.Page=="Schede"),"Almeno una scheda selezionata");
        var sub=valid.Clone();sub.SubCount=1;Require(PosValidation.Check(sub).Any(x=>x.Page=="Dati_Sub"),"Subappaltatori dichiarati ma mancanti");
        var h=valid.Clone();h.Workers[2][1]="Muratore, addetto alle emergenze";h.Workers[2][2]="1";h.CustomRoles=new List<string>{"Muratore"};var g=PosCatalog.From(h);g.CustomRoles!.Clear();var recovered=PosCatalog.ForRevision(h,g);Require(recovered.Workers[2][1]=="Muratore, addetto alle emergenze"&&PersonnelRules.Options(g,recovered.Workers.Select(w=>w[1])).Contains("Muratore, addetto alle emergenze")&&g.CustomRoles.Count==0,"Recupero mansione storica eliminata senza reinserirla nel catalogo");
        var path2=Path.Combine(Path.GetTempPath(),"myrthapos-roles-"+Guid.NewGuid().ToString("N"));try{custom.Save(path2);Require(PosData.Load(path2).CustomRoles!.Contains("Muratore"),"Persistenza catalogo mansioni JSON");}finally{File.Delete(path2);}
        var blockedLayout=new Layout(Path.Combine(Path.GetTempPath(),"myrthapos-blocked-"+Guid.NewGuid().ToString("N")));bool blocked=false;try{PosArchive.Generate(noJob,blockedLayout);}catch(InvalidDataException){blocked=true;}Require(blocked&&!Directory.Exists(blockedLayout.Root),"POS incompleto: arresto prima della creazione dei file");
        File.WriteAllLines(path,log);return 0;
    }catch(Exception ex){log.Add("ERRORE - "+ex);File.WriteAllLines(path,log);return 1;}}
}
