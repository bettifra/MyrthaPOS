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
        File.WriteAllLines(path,log);return 0;
    }catch(Exception ex){log.Add("ERRORE - "+ex);File.WriteAllLines(path,log);return 1;}}
}
