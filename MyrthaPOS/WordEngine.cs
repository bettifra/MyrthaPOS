using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace MyrthaPOS;
internal static class WordEngine
{
    const string Marker="[[SCHEDE_LAVORAZIONE]]";
    static object? Find(dynamic range,string token){dynamic r=range.Duplicate;dynamic f=r.Find;f.ClearFormatting();f.Text=token;f.Forward=true;f.Wrap=0;f.MatchWildcards=false;f.MatchCase=false;return (bool)f.Execute()? (object)r:null;}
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
    static void FillSubs(dynamic doc,PosData p,List<string[]> selected){ListText(doc,"[[ELENCO_SUBAPPALTATORI]]",selected.Select(x=>PosData.Cell(x,0)));dynamic anchor=Required(doc,"[[SUB]]");dynamic table=anchor.Tables[1];Replace(doc,"[[TABELLE_SUBAPPALTATORI]]","");if(selected.Count==0){table.Delete();return;}
        var tables=new List<object>{(object)table};dynamic previous=table;
        for(int i=1;i<selected.Count;i++){
            dynamic rg=previous.Range.Duplicate;rg.Collapse(0);rg.InsertAfter("\r\r");rg.Collapse(0);int pos=(int)rg.Start;rg.FormattedText=table.Range.FormattedText;
            object? next=null;for(int j=1;j<=(int)doc.Tables.Count;j++){dynamic t=doc.Tables[j];if((int)t.Range.Start>=pos){next=(object)t;break;}}
            if(next==null)throw new InvalidDataException("Impossibile duplicare la tabella subappaltatori.");tables.Add(next);previous=next;
        }
        for(int i=0;i<tables.Count;i++){dynamic t=tables[i];for(int j=0;j<PosData.SubKeys.Length;j++){object? hit=Find(t.Range,"[["+PosData.SubKeys[j]+"]]");if(hit==null)throw new InvalidDataException("Campo subappaltatore mancante: "+PosData.SubKeys[j]);((dynamic)hit).Text=PosData.Cell(selected[i],j);}}
    }
    static string Format(string key,string value){if((key=="EURO_LAV"||key=="EURO_SIC")&&(decimal.TryParse(value,NumberStyles.Number,CultureInfo.GetCultureInfo("it-IT"),out var n)||decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out n)))return "€ "+n.ToString("N0",CultureInfo.GetCultureInfo("it-IT"));return value;}
    public static List<string> Check(PosData p,Layout layout){var errors=new List<string>();if(!File.Exists(Path.Combine(layout.Templates,"POS_Modello.docx")))errors.Add("Manca Template/POS_Modello.docx");var jobs=p.Jobs.Where(x=>PosData.Yes(PosData.Cell(x,0))).ToList();if(jobs.Count==0)errors.Add("Seleziona almeno una scheda di lavorazione.");foreach(var j in jobs){try{if(!File.Exists(layout.SheetPath(PosData.Cell(j,1))))errors.Add("Scheda non trovata: "+PosData.Cell(j,1));}catch(Exception e){errors.Add(e.Message);}if(!int.TryParse(PosData.Cell(j,2),out _))errors.Add("Ordine non valido: "+PosData.Cell(j,1));}
        if(p.SubCount<0||p.SubCount>PosData.MaxSubs)errors.Add("Numero subappaltatori non valido.");var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<Math.Clamp(p.SubCount,0,PosData.MaxSubs);i++){string name=p.Subs.ElementAtOrDefault(i)??"";if(string.IsNullOrWhiteSpace(name)){errors.Add("Seleziona il subappaltatore "+(i+1)+".");continue;}if(!used.Add(name))errors.Add("Subappaltatore duplicato: "+name);if(!p.SubDirectory.Any(x=>string.Equals(PosData.Cell(x,0),name,StringComparison.OrdinalIgnoreCase)))errors.Add("Subappaltatore assente dalla rubrica: "+name);}
        if(p.Workers.Any(w=>PosData.Yes(PosData.Cell(w,3))&&!PosData.Yes(PosData.Cell(w,2))))errors.Add("Un addetto emergenze non risulta presente.");return errors;}
    public static string Generate(PosData p,Layout layout,string output,IReadOnlyList<PosRevision> history){var errors=Check(p,layout);if(errors.Count>0)throw new InvalidDataException(string.Join("\n",errors));var type=Type.GetTypeFromProgID("Word.Application")??throw new InvalidOperationException("Microsoft Word desktop non è disponibile.");dynamic? app=null;dynamic? doc=null;dynamic? sheet=null;try{
        app=Activator.CreateInstance(type)!;app.Visible=false;app.DisplayAlerts=0;app.AutomationSecurity=3;
        doc=app.Documents.Open(FileName:Path.Combine(layout.Templates,"POS_Modello.docx"),ReadOnly:true,AddToRecentFiles:false,Visible:false);
        // Prima lo storico, poi i segnaposto della revisione corrente.
        FillHistory(doc,history);
        p.Lookup();if(ReplaceStory(doc,"[[REV_NUM]]",p.Get("REVISIONE"))==0)throw new InvalidDataException("Nel modello Word manca [[REV_NUM]] per la revisione corrente (copertina).");ReplaceStory(doc,"[[REV_DESC]]",p.Get("REV_DESC"));
        ReplaceStory(doc,"[[DATA]]",p.Get("DATA"));
        foreach(var k in PosData.Keys.Where(k=>k!="REV_DESC"&&k!="DATA"))Replace(doc,"[["+k+"]]",Format(k,p.Get(k)));
        var subs=p.Subs.Take(p.SubCount).Where(x=>!string.IsNullOrWhiteSpace(x)).Select(n=>p.SubDirectory.First(x=>string.Equals(PosData.Cell(x,0),n,StringComparison.OrdinalIgnoreCase))).ToList();FillSubs(doc,p,subs);
        FillRows(doc,"[[LAVORATORE_NOME]]",p.Workers.Where(x=>PosData.Yes(PosData.Cell(x,2))),2);
        ListText(doc,"[[ELENCO_ADDETTI_EMERGENZE]]",p.Workers.Where(x=>PosData.Yes(PosData.Cell(x,2))&&PosData.Yes(PosData.Cell(x,3))).Select(x=>PosData.Cell(x,0)));
        FillRows(doc,"[[CHIMICO_SOSTANZA]]",p.Chemicals.Where(x=>PosData.Yes(PosData.Cell(x,3))),3);
        var jobs=p.Jobs.Where(x=>PosData.Yes(PosData.Cell(x,0))).OrderBy(x=>PosData.Number(PosData.Cell(x,2))).ToList();ListText(doc,"[[ELENCO_LAVORAZIONI]]",jobs.Select(x=>PosData.Cell(x,3)));
        // Insert each file before the still-existing marker, re-finding it after each insertion.
        for(int i=0;i<jobs.Count;i++){
            string path=layout.SheetPath(PosData.Cell(jobs[i],1));sheet=app.Documents.Open(FileName:path,ReadOnly:true,AddToRecentFiles:false,Visible:false);
            string title=((string)sheet.Paragraphs[1].Range.Text).Trim('\r','\a',' ','\n');if(title.Length==0)title=Path.GetFileNameWithoutExtension(path);sheet.Close(SaveChanges:0);sheet=null;
            dynamic m=Required(doc,Marker);int pos=(int)m.Start;dynamic insertion=doc.Range(pos,pos);if(i>0){insertion.InsertBreak(7);m=Required(doc,Marker);pos=(int)m.Start;insertion=doc.Range(pos,pos);}
            insertion.InsertFile(FileName:path,ConfirmConversions:false,Link:false,Attachment:false);
            // Marker stays outside the inserted document. Ensure separation even if the source ends without a paragraph.
            dynamic end=Required(doc,Marker);int endPos=(int)end.Start;if(endPos<=pos)throw new InvalidDataException("Inserimento scheda non riuscito: "+path);
            dynamic first=doc.Range(pos,Math.Min(pos+1,endPos)).Paragraphs[1].Range;
            string original=((string)first.Text).TrimEnd('\r','\a');if(original.Contains(Marker))throw new InvalidDataException("Separazione scheda non riuscita: "+path);
            // Same numbering and formatting as the original VBA.
            first.Text="21."+(i+1)+" "+title+"\r";dynamic heading=doc.Range(pos,pos+1).Paragraphs[1].Range;heading.Style=-3;heading.Font.Name="Calibri Light";heading.Font.Size=14;heading.Font.Color=46+116*256+181*65536;heading.Font.Bold=0;
        }
        dynamic marker=Required(doc,Marker);marker.Text="";
        var formats=new HashSet<string>(new[]{"descrizione attività:","sottofasi:","valutazione del rischio relativo alle attrezzature/sotanze impiegate:","valutazione del rischio relativo alle attrezzature/sostanze impiegate:","valutazione del rischio relativo alle sottofasi:"},StringComparer.OrdinalIgnoreCase);
        foreach(dynamic par in doc.Paragraphs){dynamic r=par.Range;string text=((string)r.Text).Trim('\r','\a',' ','\n');if(formats.Contains(text)){r.ParagraphFormat.Alignment=0;r.Font.Name="Calibri Light";r.Font.Size=10;r.Font.Color=0;r.Font.Bold=-1;r.Font.Underline=1;}}
        doc.Repaginate();doc.Fields.Update();foreach(dynamic toc in doc.TablesOfContents)toc.Update();doc.Repaginate();foreach(dynamic toc in doc.TablesOfContents)toc.Update();
        string body=(string)doc.Content.Text;var remaining=Regex.Matches(body,@"\[\[[A-Z_0-9]+\]\]").Select(x=>x.Value).Distinct().ToList();if(remaining.Count>0)throw new InvalidDataException("Segnaposto non compilati: "+string.Join(", ",remaining));
        if(File.Exists(output))throw new IOException("Il file Word esiste già.");
        doc.SaveAs2(FileName:output,FileFormat:12);doc.Close(SaveChanges:0);doc=null;return output;
    }finally{if(sheet!=null)try{sheet.Close(SaveChanges:0);}catch{}if(doc!=null)try{doc.Close(SaveChanges:0);}catch{}if(app!=null){try{app.Quit(SaveChanges:0);}catch{}try{Marshal.FinalReleaseComObject(app);}catch{}}}}
}
