using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace MyrthaPOS;
internal static class WordEngine
{
    const string Marker="[[SCHEDE_LAVORAZIONE]]";
    static object? Find(dynamic range,string token){dynamic r=range.Duplicate;dynamic f=r.Find;f.ClearFormatting();f.Text=token;f.Forward=true;f.Wrap=0;f.MatchWildcards=false;f.MatchCase=false;f.MatchWholeWord=false;return (bool)f.Execute()? (object)r:null;}
    static dynamic Required(dynamic doc,string token){return Find(doc.Content,token)??throw new InvalidDataException("Nel modello Word manca "+token);}
    static void Replace(dynamic doc,string token,string value){int start=(int)doc.Content.Start;while(start<(int)doc.Content.End){dynamic range=doc.Range(start,doc.Content.End);object? hit=Find(range,token);if(hit==null)break;dynamic r=hit;r.Text=value;start=(int)r.End;}}
    static void ListText(dynamic doc,string token,IEnumerable<string> values){dynamic r=Required(doc,token);string text=string.Join("\r",values.Where(x=>!string.IsNullOrWhiteSpace(x)));r.Text=text;if(text.Length>0)r.ListFormat.ApplyBulletDefault();}
    static void FillRows(dynamic doc,string token,IEnumerable<string[]> data,int count){dynamic hit=Required(doc,token);dynamic table=hit.Tables[1];dynamic model=table.Rows[hit.Cells[1].RowIndex];foreach(var row in data){dynamic added=table.Rows.Add(model);for(int j=0;j<count;j++)added.Cells[j+1].Range.Text=PosData.Cell(row,j);}model.Delete();}
    const string HistoryNum="[[STORICO_REV_NUM]]",HistoryDate="[[STORICO_REV_DATA]]",HistoryDesc="[[STORICO_REV_DESC]]";
    static void FillHistory(dynamic doc,IReadOnlyList<PosRevision> history){
        dynamic hit=Required(doc,HistoryNum);dynamic table=hit.Tables[1];int row=(int)hit.Cells[1].RowIndex;
        if((int)hit.Cells[1].ColumnIndex!=1||(int)table.Columns.Count!=3||row!=2)throw new InvalidDataException("Tabella revisioni: inserisci i tre segnaposto nella prima riga dati, sotto le intestazioni.");
        if(Find(table.Cell(row,2).Range,HistoryDate)==null||Find(table.Cell(row,3).Range,HistoryDesc)==null)throw new InvalidDataException("Mancano i segnaposto dello storico nelle colonne Data e Descrizione.");
        // Non sovrascrivere righe contenenti testo inserito manualmente nel modello.
        for(int i=row+1;i<=(int)table.Rows.Count;i++)for(int j=1;j<=3;j++)if(((string)table.Cell(i,j).Range.Text).Trim('\r','\a',' ','\n').Length>0)throw new InvalidDataException("La tabella storico deve contenere solo la riga modello e righe vuote.");
        foreach(var revision in history.OrderBy(x=>x.Number)){
            if(row>(int)table.Rows.Count)table.Rows.Add();
            string[] values={"Rev."+revision.Display,revision.Date,revision.Description};
            for(int j=1;j<=3;j++){dynamic cell=table.Cell(row,j).Range;cell.End=(int)cell.End-1;cell.Text=values[j-1];}
            row++;
        }
    }
    static int ReplaceStory(dynamic doc,string token,string value){
        int count=0;
        foreach(dynamic story in doc.StoryRanges){dynamic? current=story;while(current!=null){int start=(int)current.Start;
            while(start<(int)current.End){dynamic range=current.Duplicate;range.Start=start;object? hit=Find(range,token);if(hit==null)break;dynamic r=hit;r.Text=value;start=(int)r.End;count++;}
            current=current.NextStoryRange;
        }}
        return count;
    }
    static void FillSubs(dynamic doc,PosData p,List<string[]> selected){ListText(doc,"[[ELENCO_SUBAPPALTATORI]]",selected.Select(x=>PosData.Cell(x,0)));dynamic anchor=Required(doc,"[[SUB]]");dynamic table=anchor.Tables[1];Replace(doc,"[[TABELLE_SUBAPPALTATORI]]",selected.Count==0?"Non applicabile.":"");if(selected.Count==0){table.Delete();return;}
        var tables=new List<object>{(object)table};dynamic previous=table;
        for(int i=1;i<selected.Count;i++){
            dynamic rg=previous.Range.Duplicate;rg.Collapse(0);rg.InsertAfter("\r\r");rg.Collapse(0);int pos=(int)rg.Start;rg.FormattedText=table.Range.FormattedText;
            object? next=null;for(int j=1;j<=(int)doc.Tables.Count;j++){dynamic t=doc.Tables[j];if((int)t.Range.Start>=pos){next=(object)t;break;}}
            if(next==null)throw new InvalidDataException("Impossibile duplicare la tabella subappaltatori.");tables.Add(next);previous=next;
        }
        for(int i=0;i<tables.Count;i++){dynamic t=tables[i];for(int j=0;j<PosData.SubKeys.Length;j++){object? hit=Find(t.Range,"[["+PosData.SubKeys[j]+"]]");if(hit==null)throw new InvalidDataException("Campo subappaltatore mancante: "+PosData.SubKeys[j]);((dynamic)hit).Text=PosData.Cell(selected[i],j);}}
    }
    static string Format(string key,string value){if((key=="EURO_LAV"||key=="EURO_SIC")&&(decimal.TryParse(value,NumberStyles.Number,CultureInfo.GetCultureInfo("it-IT"),out var n)||decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out n)))return "€ "+n.ToString("N0",CultureInfo.GetCultureInfo("it-IT"));return value;}
    static readonly string[] RequiredTemplateKeys=("CHIMICO_PRODUTTORE CHIMICO_SOSTANZA CHIMICO_UTILIZZO CITTA_CANTIERE CITTA_SUB COMMITTENTE CSE CSP DATA DL_SUB ELENCO_ADDETTI_EMERGENZE ELENCO_LAVORAZIONI ELENCO_SUBAPPALTATORI EMAIL_CC EMAIL_CSE EMAIL_CSP EMAIL_DT EMAIL_RUP_RL EURO_LAV EURO_SIC E_SUB F_LAV GG_LAV IND_CSE IND_CSP IND_RUP_RL IND_SUB IVA_CSE IVA_CSP IVA_SUB I_LAV LAVORATORE_MANSIONE LAVORATORE_NOME MAX_LAV MC_SUB NOME_CANTIERE NOME_CC NOME_DT RLS_SUB RSPP_SUB RUP_RL SCHEDE_LAVORAZIONE SUB TABELLE_SUBAPPALTATORI TEL_CC TEL_CSE TEL_CSP TEL_DT TEL_RUP_RL T_SUB VIA_CANTIERE REV_NUM STORICO_REV_NUM STORICO_REV_DATA STORICO_REV_DESC DESCRIZIONE_LAVORI DESCRIZIONE_APPALTO DESCRIZIONE_SUBAPPALTO").Split(' ');
    // Resolve the chapter from the body of the template, never from the cached TOC.
    // The existing template uses literal chapter numbers (not Word list numbering).
    internal static int WorkChapterNumber(XDocument document,XDocument styles){
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var body=document.Root?.Element(w+"body")??throw new InvalidDataException("Modello Word senza documento principale.");
        string Text(XElement para)=>string.Concat(para.Descendants().Where(t=>t.Name==w+"t"||t.Name==w+"tab"||t.Name==w+"br").Select(t=>t.Name==w+"t"?t.Value:" "));
        var markers=body.Descendants(w+"p").Where(p=>Text(p).Contains(Marker,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(markers.Length!=1||markers[0].Parent!=body||!string.Equals(Text(markers[0]).Trim(),Marker,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Il segnaposto "+Marker+" deve comparire una sola volta, in un paragrafo autonomo nel corpo del modello.");
        var byId=styles.Descendants(w+"style").Where(x=>(string?)x.Attribute(w+"type")=="paragraph"&&x.Attribute(w+"styleId")!=null)
            .ToDictionary(x=>x.Attribute(w+"styleId")!.Value,StringComparer.OrdinalIgnoreCase);
        bool IsChapter(XElement para){
            var pr=para.Element(w+"pPr");
            var level=(string?)pr?.Element(w+"outlineLvl")?.Attribute(w+"val");
            if(level!=null)return level=="0";
            string? id=(string?)pr?.Element(w+"pStyle")?.Attribute(w+"val");
            var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while(!string.IsNullOrEmpty(id)&&visited.Add(id)&&byId.TryGetValue(id,out var style)){
                level=(string?)style.Element(w+"pPr")?.Element(w+"outlineLvl")?.Attribute(w+"val");
                if(level!=null)return level=="0";
                if(string.Equals((string?)style.Element(w+"name")?.Attribute(w+"val"),"heading 1",StringComparison.OrdinalIgnoreCase))return true;
                id=(string?)style.Element(w+"basedOn")?.Attribute(w+"val");
            }
            return false;
        }
        var chapter=markers[0].ElementsBeforeSelf(w+"p").Reverse().FirstOrDefault(IsChapter);
        if(chapter==null)throw new InvalidDataException("Prima di "+Marker+" manca un capitolo con stile Titolo 1 (livello struttura 1).");
        string title=Text(chapter).Trim();
        var match=Regex.Match(title,@"^([1-9][0-9]*)(?:[.)]\s+|[.)](?=[^\d\s])|\s+)\S");
        if(!match.Success||!int.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int number))
            throw new InvalidDataException("Il capitolo delle lavorazioni deve iniziare con un numero scritto nel titolo, ad esempio '20. FASI LAVORATIVE E PROGRAMMA DI LAVORO'. Titolo trovato: "+title+". La numerazione automatica degli elenchi Word non è supportata.");
        return number;
    }
    internal static string WorkSheetHeading(int chapter,int index,string title)=>chapter.ToString(CultureInfo.InvariantCulture)+"."+index.ToString(CultureInfo.InvariantCulture)+" "+title;
    internal static List<string> CheckTemplate(string file)=>CheckTemplate(file,out _);
    static List<string> CheckTemplate(string file,out int chapterNumber){
        chapterNumber=0;
        var errors=new List<string>();if(!File.Exists(file)){errors.Add("Manca Template/POS_Modello.docx");return errors;}
        try{using var zip=ZipFile.OpenRead(file);XNamespace ns="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);bool bodyFound=false;
            foreach(var entry in zip.Entries.Where(x=>Regex.IsMatch(x.FullName,@"^word/(document|header\d+|footer\d+)\.xml$"))){using var stream=entry.Open();var xml=XDocument.Load(stream);if(entry.FullName=="word/document.xml"){bodyFound=true;errors.AddRange(DescriptionWord.CheckAnchors(xml));
                try{var stylesEntry=zip.GetEntry("word/styles.xml")??throw new InvalidDataException("Modello Word senza definizione degli stili.");using var stylesStream=stylesEntry.Open();chapterNumber=WorkChapterNumber(xml,XDocument.Load(stylesStream));}
                catch(InvalidDataException ex){errors.Add(ex.Message);}
            }foreach(var para in xml.Descendants(ns+"p")){string text=string.Concat(para.Descendants(ns+"t").Select(x=>x.Value));foreach(Match hit in Regex.Matches(text,@"\[\[([A-Z_0-9]+)\]\]",RegexOptions.IgnoreCase))keys.Add(hit.Groups[1].Value);}}
            if(!bodyFound)errors.Add("Modello Word senza documento principale.");
            var required=RequiredTemplateKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);var allowed=required.Concat(PosData.Keys).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing=required.Where(x=>!keys.Contains(x)).OrderBy(x=>x).ToArray();if(missing.Length>0)errors.Add("Modello Word: mancano i segnaposto "+string.Join(", ",missing.Select(x=>"[["+x+"]]")));
            var unknown=keys.Where(x=>!allowed.Contains(x)).OrderBy(x=>x).ToArray();if(unknown.Length>0)errors.Add("Modello Word: segnaposto non riconosciuti "+string.Join(", ",unknown.Select(x=>"[["+x+"]]")));
        }catch(Exception ex){errors.Add("Impossibile verificare il modello Word: "+ex.Message);}return errors;
    }
    public static List<string> Check(PosData p,Layout layout)=>Check(p,layout,out _);
    static List<string> Check(PosData p,Layout layout,out int chapterNumber){var errors=CheckTemplate(Path.Combine(layout.Templates,"POS_Modello.docx"),out chapterNumber);var jobs=p.Jobs.Where(x=>PosData.Yes(PosData.Cell(x,0))).ToList();if(jobs.Count==0)errors.Add("Seleziona almeno una scheda di lavorazione.");foreach(var j in jobs){try{if(!File.Exists(layout.SheetPath(PosData.Cell(j,1))))errors.Add("Scheda non trovata: "+PosData.Cell(j,1));}catch(Exception e){errors.Add(e.Message);}if(!int.TryParse(PosData.Cell(j,2),out _))errors.Add("Ordine non valido: "+PosData.Cell(j,1));}
        if(p.SubCount<0||p.SubCount>PosData.MaxSubs)errors.Add("Numero subappaltatori non valido.");var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<Math.Clamp(p.SubCount,0,PosData.MaxSubs);i++){string name=p.Subs.ElementAtOrDefault(i)??"";if(string.IsNullOrWhiteSpace(name)){errors.Add("Seleziona il subappaltatore "+(i+1)+".");continue;}if(!used.Add(name))errors.Add("Subappaltatore duplicato: "+name);if(!p.SubDirectory.Any(x=>string.Equals(PosData.Cell(x,0),name,StringComparison.OrdinalIgnoreCase)))errors.Add("Subappaltatore assente dalla rubrica: "+name);}
        return errors;}
    public static string Generate(PosData p,Layout layout,string output,IReadOnlyList<PosRevision> history){var errors=Check(p,layout,out int chapterNumber);if(errors.Count>0)throw new InvalidDataException(string.Join("\n",errors));var type=Type.GetTypeFromProgID("Word.Application")??throw new InvalidOperationException("Microsoft Word desktop non è disponibile.");dynamic? app=null;dynamic? doc=null;dynamic? sheet=null;string? sizingDraft=null;string phase="Avvio di Microsoft Word";try{
        app=Activator.CreateInstance(type)!;app.Visible=false;app.ScreenUpdating=false;app.DisplayAlerts=0;app.AutomationSecurity=3;
        phase="Apertura modello POS";doc=app.Documents.Open(FileName:Path.Combine(layout.Templates,"POS_Modello.docx"),ReadOnly:true,AddToRecentFiles:false,Visible:false);
        // Prima lo storico, poi i segnaposto della revisione corrente.
        phase="Compilazione storico revisioni";FillHistory(doc,history);
        phase="Sostituzione segnaposto anagrafici";p.Lookup();
        if(ReplaceStory(doc,"[[REV_NUM]]",p.Get("REVISIONE"))==0)throw new InvalidDataException("Nel modello Word manca [[REV_NUM]] per la revisione corrente (copertina).");
        foreach(var k in PosData.Keys){phase="Sostituzione segnaposto "+k;ReplaceStory(doc,"[["+k+"]]",Format(k,p.Get(k)));}
        phase="Compilazione subappaltatori";
        var subs=p.Subs.Take(p.SubCount).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(n=>p.SubDirectory.First(x=>string.Equals(PosData.Cell(x,0),n,StringComparison.OrdinalIgnoreCase))).ToList();FillSubs(doc,p,subs);
        phase="Tabella lavoratori";FillRows(doc,"[[LAVORATORE_NOME]]",p.Workers.Where(x=>PosData.Yes(PosData.Cell(x,2))),2);
        phase="Elenco addetti alle emergenze";ListText(doc,"[[ELENCO_ADDETTI_EMERGENZE]]",p.Workers.Where(x=>PosData.Yes(PosData.Cell(x,2))&&PosData.Yes(PosData.Cell(x,3))).Select(x=>PosData.Cell(x,0)));
        phase="Tabella prodotti chimici";FillRows(doc,"[[CHIMICO_SOSTANZA]]",p.Chemicals.Where(x=>PosData.Yes(PosData.Cell(x,3))),3);
        phase="Elenco lavorazioni";var jobs=p.Jobs.Where(x=>PosData.Yes(PosData.Cell(x,0))).OrderBy(x=>PosData.Number(PosData.Cell(x,2))).ToList();ListText(doc,"[[ELENCO_LAVORAZIONI]]",jobs.Select(x=>PosData.Cell(x,3)));
        // Insert each file before the still-existing marker, re-finding it after each insertion.
        for(int i=0;i<jobs.Count;i++){
            string path=layout.SheetPath(PosData.Cell(jobs[i],1));
            phase="Lettura titolo scheda "+(i+1)+": "+Path.GetFileName(path);
            sheet=app.Documents.Open(FileName:path,ReadOnly:true,AddToRecentFiles:false,Visible:false);
            string title=((string)sheet.Paragraphs[1].Range.Text).Trim('\r','\a',' ','\n');if(title.Length==0)title=Path.GetFileNameWithoutExtension(path);sheet.Close(SaveChanges:0);sheet=null;
            phase="Inserimento scheda "+(i+1)+": "+Path.GetFileName(path);
            dynamic m=Required(doc,Marker);int pos=(int)m.Start;dynamic insertion=doc.Range(pos,pos);if(i>0){insertion.InsertBreak(7);m=Required(doc,Marker);pos=(int)m.Start;insertion=doc.Range(pos,pos);}
            insertion.InsertFile(FileName:path,ConfirmConversions:false,Link:false,Attachment:false);
            // Marker stays outside the inserted document. Ensure separation even if the source ends without a paragraph.
            dynamic end=Required(doc,Marker);int endPos=(int)end.Start;if(endPos<=pos)throw new InvalidDataException("Inserimento scheda non riuscito: "+path);
            dynamic first=doc.Range(pos,Math.Min(pos+1,endPos)).Paragraphs[1].Range;
            string original=((string)first.Text).TrimEnd('\r','\a');if(original.Contains(Marker))throw new InvalidDataException("Separazione scheda non riuscita: "+path);
            phase="Formattazione titolo scheda "+(i+1)+": "+Path.GetFileName(path);
            // Inherit Heading 2 from the POS template. Do not copy direct font settings into the TOC.
            first.Text=WorkSheetHeading(chapterNumber,i+1,title)+"\r";
            dynamic heading=doc.Range(pos,pos+1).Paragraphs[1].Range;
            heading.Style=-3;
            heading.Font.Reset();
            // Existing template subheadings use bold as direct formatting.
            heading.Font.Bold=-1;
        }
        phase="Chiusura elenco schede";dynamic marker=Required(doc,Marker);marker.Text="";
        var formats=new HashSet<string>(new[]{"descrizione attività:","sottofasi:","valutazione del rischio relativo alle attrezzature/sotanze impiegate:","valutazione del rischio relativo alle attrezzature/sostanze impiegate:","valutazione del rischio relativo alle sottofasi:"},StringComparer.OrdinalIgnoreCase);
        phase="Formattazione schede lavorazione";foreach(string phrase in formats){int start=0;while(start<(int)doc.Content.End){object? match=Find(doc.Range(start,doc.Content.End),phrase);if(match==null)break;dynamic hit=match;dynamic r=hit.Paragraphs[1].Range;start=Math.Max((int)hit.End,(int)r.End);string text=((string)r.Text).Trim('\r','\a',' ','\n');if(!formats.Contains(text))continue;r.ParagraphFormat.Alignment=0;r.Font.Name="Calibri Light";r.Font.Size=10;r.Font.Color=0;r.Font.Bold=-1;r.Font.Underline=1;}}
        phase="Impaginazione descrizioni";var repairs=DescriptionWord.Render((object)doc,p,layout);
        if(repairs.Count>0){phase="Inserimento diretto immagini DOCX";sizingDraft=Path.Combine(Path.GetDirectoryName(layout.State)!,"myrtha-size-"+Guid.NewGuid().ToString("N")+".docx");doc=DescriptionWord.ReopenWithImages((object)app,(object)doc,sizingDraft,repairs);}
        phase="Impaginazione documento";doc.Repaginate();phase="Aggiornamento campi";doc.Fields.Update();
        phase="Aggiornamento indice";for(int i=1;i<=(int)doc.TablesOfContents.Count;i++)doc.TablesOfContents[i].Update();
        phase="Aggiornamento numeri pagina";doc.Repaginate();for(int i=1;i<=(int)doc.TablesOfContents.Count;i++)doc.TablesOfContents[i].UpdatePageNumbers();
        phase="Verifica segnaposto residui";var remaining=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(dynamic story in doc.StoryRanges){dynamic? current=story;while(current!=null){foreach(Match hit in Regex.Matches((string)current.Text,@"\[\[[A-Z_0-9]+\]\]",RegexOptions.IgnoreCase))remaining.Add(hit.Value);current=current.NextStoryRange;}}if(remaining.Count>0)throw new InvalidDataException("Segnaposto non compilati: "+string.Join(", ",remaining));
        if(File.Exists(output))throw new IOException("Il file Word esiste già.");
        phase="Salvataggio documento DOCX";doc.SaveAs2(FileName:output,FileFormat:12);phase="Chiusura documento";doc.Close(SaveChanges:0);doc=null;phase="Verifica immagini incorporate DOCX";DescriptionImagePackage.Verify(output,repairs);return output;
    }catch(Exception ex){throw WordDiagnostics.At(phase,ex);}finally{if(sheet!=null)try{sheet.Close(SaveChanges:0);}catch{}if(doc!=null)try{doc.Close(SaveChanges:0);}catch{}if(app!=null){try{app.Quit(SaveChanges:0);}catch{}try{Marshal.FinalReleaseComObject(app);}catch{}}if(sizingDraft!=null)try{File.Delete(sizingDraft);}catch(IOException){}catch(UnauthorizedAccessException){}}}
}

// Registro locale solo su errore, senza telemetria né scritture durante la generazione.
internal static class WordDiagnostics
{
    public static Exception At(string phase,Exception ex)=>new InvalidOperationException(phase+": "+ex.Message,ex);
    public static string Report(Layout layout,string operation,Exception ex){
        Exception root=ex.GetBaseException();string code=$"0x{unchecked((uint)root.HResult):X8}";
        string name=Path.Combine(Path.GetDirectoryName(layout.State)!,"diagnostica_word.txt");
        string message=operation+" non riuscita.\n\n"+ex.Message+"\n\nHRESULT: "+code;
        try{Directory.CreateDirectory(Path.GetDirectoryName(name)!);File.WriteAllText(name,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" | MyrthaPOS 0.9.8 | "+operation+Environment.NewLine+"HRESULT: "+code+Environment.NewLine+ex.ToString());return message+"\n\nDettaglio tecnico salvato in Dati/diagnostica_word.txt.";}
        catch(Exception){return message+"\n\nImpossibile scrivere il registro di diagnostica sulla cartella Dati.";}
    }
}
