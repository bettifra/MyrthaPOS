using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text.RegularExpressions;

namespace MyrthaPOS;
internal static class DescriptionWord
{
    const double Cm=72d/2.54;
    static string Token(int section)=>"[["+DescriptionRules.Keys[section]+"]]";
    static dynamic Find(dynamic doc,string token){dynamic range=doc.Content.Duplicate;dynamic search=range.Find;search.ClearFormatting();search.Text=token;search.Forward=true;search.Wrap=0;search.MatchWildcards=false;search.MatchCase=true;search.MatchWholeWord=false;if(!(bool)search.Execute())throw new InvalidDataException("Nel modello Word manca "+token);return range;}
    public static List<string> CheckAnchors(string file){using var zip=ZipFile.OpenRead(file);using var stream=(zip.GetEntry("word/document.xml")??throw new InvalidDataException("Modello Word senza documento principale.")).Open();return CheckAnchors(XDocument.Load(stream));}
    internal static List<string> CheckAnchors(XDocument xml){var errors=new List<string>();XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";var body=xml.Root!.Element(w+"body")!;var children=body.Elements().ToList();var indexes=new List<int>();
        for(int i=0;i<3;i++){string token=Token(i);var matches=body.Descendants(w+"p").Where(p=>string.Concat(p.Descendants(w+"t").Select(t=>t.Value)).Contains(token,StringComparison.Ordinal)).ToList();if(matches.Count!=1||matches[0].Parent!=body||string.Concat(matches[0].Descendants(w+"t").Select(t=>t.Value)).Trim()!=token||matches[0].Descendants(w+"drawing").Any()||matches[0].Descendants(w+"br").Any()){errors.Add("Modello Word: "+token+" deve comparire una sola volta, in un paragrafo autonomo nel corpo del documento.");indexes.Add(-1);}else indexes.Add(children.IndexOf(matches[0]));}
        if(indexes.All(x=>x>=0)){
            string Text(XElement element)=>string.Concat(element.Descendants(w+"t").Select(t=>t.Value)).Trim();
            string Normalize(string text)=>Regex.Replace(text.Replace('’','\''),@"^5(?:\.[123])?\.?\s*", "").Trim().ToUpperInvariant();
            var titles=DescriptionRules.Titles.Append("Dati identificativi dell'impresa subappaltatrice").Select(Normalize).ToArray();
            var headings=titles.Select(title=>children.FindIndex(e=>e.Name==w+"p"&&Normalize(Text(e))==title)).ToArray();
            if(headings.Any(i=>i<0)||!headings.SequenceEqual(headings.OrderBy(i=>i)))errors.Add("Modello Word: conservare le quattro intestazioni originali dei capitoli descrittivi e dei dati subappaltatori.");
            else for(int i=0;i<3;i++){
                if(indexes[i]<=headings[i]||indexes[i]>=headings[i+1]){errors.Add("Modello Word: segnaposto fuori dalla sezione "+DescriptionRules.Titles[i]+".");continue;}
                int listIndex=-1;
                for(int j=headings[i]+1;j<headings[i+1];j++){
                    if(j==indexes[i])continue;var e=children[j];string text=Text(e);if(i==2&&text=="[[ELENCO_SUBAPPALTATORI]]"){listIndex=j;continue;}
                    if(text.Length>0||e.Name!=w+"p"||e.Descendants(w+"drawing").Any()||e.Descendants(w+"pict").Any())errors.Add("Modello Word: rimuovere i testi e le immagini di esempio da "+DescriptionRules.Titles[i]+"; lasciare solo il nuovo segnaposto"+(i==2?" e [[ELENCO_SUBAPPALTATORI]]":"")+".");
                }
                if(i==2&&listIndex<=indexes[i])errors.Add("Modello Word: [[ELENCO_SUBAPPALTATORI]] deve seguire [[DESCRIZIONE_SUBAPPALTO]] prima del capitolo successivo.");
            }
        }
        return errors.Distinct().ToList();
    }
    sealed class RenderContext
    {
        readonly dynamic doc; readonly string token,folder,font;readonly float fontSize;readonly double pageWidth,pageHeight;string operation="Preparazione blocco";
        public RenderContext(dynamic doc,string token,string folder){this.doc=doc;this.token=token;this.folder=folder;dynamic mark=Find(doc,token);dynamic page=mark.Sections[1].PageSetup;pageWidth=(double)page.PageWidth-(double)page.LeftMargin-(double)page.RightMargin-(double)page.Gutter;pageHeight=(double)page.PageHeight-(double)page.TopMargin-(double)page.BottomMargin;if(pageWidth<8*Cm||pageHeight<8*Cm)throw new InvalidDataException("Margini del modello incompatibili con l’editor.");font=(string)mark.Font.Name;fontSize=(float)mark.Font.Size;if(string.IsNullOrWhiteSpace(font))font="Calibri";if(fontSize<8||fontSize>24)fontSize=11;}
        int Start(){dynamic mark=Find(doc,token);dynamic para=mark.Paragraphs[1].Range;int start=(int)para.Start;dynamic insertion=doc.Range(start,start);insertion.InsertBefore("\r");return start;}
        dynamic Para(int position)=>doc.Range(position,position+1).Paragraphs[1].Range;
        void Format(dynamic r,int align,bool keepNext=false){r.ParagraphFormat.Alignment=align;r.ParagraphFormat.SpaceBefore=0;r.ParagraphFormat.SpaceAfter=6;r.ParagraphFormat.KeepWithNext=keepNext?-1:0;r.ParagraphFormat.KeepTogether=0;r.ParagraphFormat.PageBreakBefore=0;r.ParagraphFormat.WidowControl=-1;r.ParagraphFormat.LineSpacingRule=0;}
        void CleanParagraph(dynamic r){r.Style=-1;if((int)r.ListFormat.ListType!=0)r.ListFormat.RemoveNumbers();r.ParagraphFormat.LeftIndent=0f;r.ParagraphFormat.RightIndent=0f;r.ParagraphFormat.FirstLineIndent=0f;r.ParagraphFormat.OutlineLevel=10;}
        void PlainFont(dynamic r,bool bold=false,bool italic=false,float? size=null){r.Font.Name=font;r.Font.Size=size??fontSize;r.Font.Color=0;r.Font.Bold=bold?-1:0;r.Font.Italic=italic?-1:0;r.Font.Underline=0;}
        void Plain(string text,bool heading=false){operation="Inserimento paragrafo";int start=Start();dynamic r=doc.Range(start,start);r.InsertBefore(text.Replace("\r\n","\r").Replace('\n','\r'));int end=(int)Find(doc,token).Paragraphs[1].Range.Start;dynamic added=doc.Range(start,end);CleanParagraph(added);Format(added,heading?0:3,heading);PlainFont(added,heading);if(heading)added.ParagraphFormat.KeepTogether=-1;}
        void Rich(DescriptionBlock block){operation="Importazione testo RTF";if(string.IsNullOrWhiteSpace(block.Rtf)){Plain(block.Text);return;}int start=Start();string path=Path.Combine(folder,Guid.NewGuid().ToString("N")+".rtf");File.WriteAllText(path,block.Rtf,new System.Text.UTF8Encoding(false));dynamic r=doc.Range(start,start);r.InsertFile(FileName:path,ConfirmConversions:false,Link:false,Attachment:false);int end=(int)Find(doc,token).Paragraphs[1].Range.Start;if(end<=start)throw new InvalidDataException("Inserimento del testo non riuscito.");dynamic added=doc.Range(start,end);Format(added,3);added.Font.Name=font;added.Font.Size=fontSize;added.Font.Color=0;
            operation="Formattazione elenchi RTF";for(int i=1;i<=(int)added.Paragraphs.Count;i++){dynamic pr=added.Paragraphs[i].Range;int type=(int)pr.ListFormat.ListType;
                if(type==0){string text=(string)pr.Text;var bullet=Regex.Match(text,@"^[ \t]*[•●][ \t]*");if(bullet.Success){dynamic prefix=doc.Range((int)pr.Start,(int)pr.Start+bullet.Length);prefix.Delete();pr.ListFormat.ApplyBulletDefault();type=(int)pr.ListFormat.ListType;}}
                if(type!=0){pr.ParagraphFormat.LeftIndent=(float)Cm;pr.ParagraphFormat.FirstLineIndent=(float)(-Cm/2);pr.ParagraphFormat.TabStops.Add((float)Cm,0,0);pr.ParagraphFormat.SpaceAfter=3;}}
        }
        string SavePng(DescriptionImage image,double? ratio=null){string path=Path.Combine(folder,Guid.NewGuid().ToString("N")+(ratio==null?image.Extension:".png"));if(ratio==null){File.WriteAllBytes(path,image.Bytes);return path;}using var original=image.Open(); // Riquadri identici, solo margini bianchi: nessun taglio.
            int w=1440,h=(int)Math.Round(w/ratio.Value);using var canvas=new Bitmap(w,h,PixelFormat.Format24bppRgb);using(var g=Graphics.FromImage(canvas)){g.Clear(Color.White);DescriptionEditor.DrawFit(g,original,new Rectangle(0,0,w,h));}canvas.Save(path,ImageFormat.Png);return path;}
        // Fit() and the paired-image canvas already define proportional target sizes in points.
        // Do not set LockAspectRatio through late-bound COM: some Word installations return E_FAIL.
        void AddShape(dynamic range,string path,double width,double height)
        {
            if(!double.IsFinite(width)||!double.IsFinite(height)||width<=0||height<=0)
                throw new InvalidDataException("Dimensioni immagine non valide.");
            string context=operation;
            const double tolerance=1.0; // Word rounding, in points.
            operation=context+" / AddPicture (incorporazione nel documento)";
            dynamic shape=doc.InlineShapes.AddPicture(FileName:path,LinkToFile:false,SaveWithDocument:true,Range:range);
            operation=context+" / Lettura dimensioni iniziali";
            double actualWidth=(double)shape.Width,actualHeight=(double)shape.Height;
            // Works with either native lock state. When Word keeps the ratio itself,
            // setting Width normally also brings Height to the desired value.
            if(Math.Abs(actualWidth-width)>tolerance){operation=context+" / Impostazione larghezza";shape.Width=(float)width;}
            operation=context+" / Lettura altezza dopo ridimensionamento";
            actualHeight=(double)shape.Height;
            if(Math.Abs(actualHeight-height)>tolerance){operation=context+" / Impostazione altezza";shape.Height=(float)height;}
            operation=context+" / Verifica dimensioni finali";
            actualWidth=(double)shape.Width;actualHeight=(double)shape.Height;
            if(!double.IsFinite(actualWidth)||!double.IsFinite(actualHeight)||actualWidth<=0||actualHeight<=0||Math.Abs(actualWidth-width)>tolerance||Math.Abs(actualHeight-height)>tolerance)
                throw new InvalidDataException($"Word non ha rispettato le dimensioni richieste: {actualWidth:F2} x {actualHeight:F2} pt anziché {width:F2} x {height:F2} pt.");
            operation=context+" / Formattazione paragrafo immagine";
        }
        double CaptionReserve(string caption,double width){if(string.IsNullOrWhiteSpace(caption))return 20;int charsPerLine=Math.Max(8,(int)(width/5));int lines=caption.Split('\n').Sum(line=>Math.Max(1,(line.Length+charsPerLine-1)/charsPerLine));return 35+lines*13;}
        void Single(DescriptionBlock b){operation="Inserimento immagine singola";var image=b.Images.Single();var source=image.Dimensions();double requested=Math.Min(b.Width*Cm,pageWidth);double maxHeight=pageHeight-CaptionReserve(image.Caption,requested)-12;var fit=DescriptionRules.Fit(source.Width,source.Height,requested,maxHeight);int start=Start();dynamic point=doc.Range(start,start);AddShape(point,SavePng(image),fit.Width,fit.Height);dynamic para=Para(start);CleanParagraph(para);Format(para,1,image.Caption.Length>0);para.ParagraphFormat.SpaceBefore=6;para.ParagraphFormat.SpaceAfter=image.Caption.Length>0?0:12;para.ParagraphFormat.KeepTogether=-1;if(image.Caption.Length>0){operation="Inserimento didascalia immagine singola";int at=Start();dynamic cap=doc.Range(at,at);cap.InsertBefore(image.Caption.Replace("\r\n","\v").Replace('\n','\v').Replace('\r','\v'));int end=(int)Find(doc,token).Paragraphs[1].Range.Start;dynamic text=doc.Range(at,end);CleanParagraph(text);Format(text,1);text.ParagraphFormat.SpaceBefore=4;text.ParagraphFormat.SpaceAfter=12;text.ParagraphFormat.KeepTogether=-1;PlainFont(text,false,true,9);}}
        void Pair(DescriptionBlock b){operation="Preparazione immagini affiancate";double ratio=DescriptionRules.Ratio(b.Ratio);double gap=Cm;double width=Math.Min(7.5*Cm,(pageWidth-gap)/2);double reserve=b.Images.Max(x=>CaptionReserve(x.Caption,width));width=Math.Min(width,(pageHeight-reserve-24)*ratio);if(width<=0)throw new InvalidDataException("Didascalia troppo lunga per le immagini affiancate.");double height=width/ratio;
            operation="Creazione tabella immagini affiancate";int start=Start();dynamic insert=doc.Range(start,start);dynamic table=doc.Tables.Add(insert,1,3);table.AllowAutoFit=false;table.PreferredWidthType=3;table.PreferredWidth=(float)(width*2+gap);table.TopPadding=0f;table.BottomPadding=0f;table.LeftPadding=0f;table.RightPadding=0f;table.Spacing=0f;table.Borders.Enable=0;table.Columns[1].SetWidth((float)width,0);table.Columns[2].SetWidth((float)gap,0);table.Columns[3].SetWidth((float)width,0);table.Rows.Alignment=1;table.Rows.AllowBreakAcrossPages=0;
            for(int i=0;i<2;i++){operation="Inserimento immagine affiancata "+(i+1);var image=b.Images[i];dynamic cell=table.Cell(1,i==0?1:3);cell.VerticalAlignment=0;dynamic cr=cell.Range;int at=(int)cr.Start;AddShape(doc.Range(at,at),SavePng(image,ratio),width,height);dynamic p=Para(at);CleanParagraph(p);Format(p,1,image.Caption.Length>0);p.ParagraphFormat.SpaceBefore=6;p.ParagraphFormat.SpaceAfter=0;p.ParagraphFormat.KeepTogether=-1;
                if(image.Caption.Length>0){operation="Didascalia immagine affiancata "+(i+1);dynamic tail=cell.Range;int pos=(int)tail.End-2;dynamic add=doc.Range(pos,pos);add.InsertBefore("\r"+image.Caption.Replace("\r\n","\v").Replace('\n','\v').Replace('\r','\v'));dynamic cap=doc.Range(pos+1,(int)cell.Range.End-1);CleanParagraph(cap);Format(cap,1);cap.ParagraphFormat.SpaceBefore=4;cap.ParagraphFormat.SpaceAfter=12;cap.ParagraphFormat.KeepTogether=-1;PlainFont(cap,false,true,9);}}
            // Il paragrafo di separazione, se rimasto dopo la tabella, non eredita lo stile della didascalia.
            operation="Verifica tabella immagini";dynamic marker=Find(doc,token);if((int)marker.Tables.Count>0)throw new InvalidDataException("Inserimento tabella non riuscito: il segnaposto è finito nella tabella.");
        }
        public void Render(IEnumerable<DescriptionBlock> blocks){int index=0;foreach(var b in blocks){index++;operation="Preparazione blocco";try{switch(b.Kind){case "text":Rich(b);break;case "heading":Plain(b.Text,true);break;case "image":Single(b);break;case "pair":Pair(b);break;case "break":operation="Interruzione pagina";int pos=Start();dynamic r=doc.Range(pos,pos);r.InsertBreak(7);break;default:throw new InvalidDataException("Tipo di contenuto sconosciuto.");}}catch(Exception ex){throw WordDiagnostics.At("Blocco "+index+" ("+b.Kind+") — "+operation,ex);}}}
        public void Finish(){dynamic mark=Find(doc,token);string text=((string)mark.Paragraphs[1].Range.Text).Trim('\r','\n',' ');if(text!=token)throw new InvalidDataException("Il segnaposto "+token+" non è più in un paragrafo autonomo.");dynamic paragraph=mark.Paragraphs[1].Range;paragraph.Delete();}
        public void Declare(PosData p)=>Plain(DescriptionRules.Declaration(p.Description.SubMode));
        public void SubTail(PosData p,bool preview){if(p.Description.SubMode!="none"&&p.SubCount>0){Plain("In particolare, interverranno le imprese:");if(preview)foreach(string n in p.Subs.Take(p.SubCount).Where(x=>!string.IsNullOrWhiteSpace(x)))Plain("• "+n);}}
    }
    public static void Render(dynamic doc,PosData p,Layout layout){string folder=Path.Combine(Path.GetDirectoryName(layout.State)!,"myrtha-description-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{for(int i=0;i<3;i++){try{var ctx=new RenderContext(doc,Token(i),folder);if(i==2){ctx.Declare(p);if(p.Description.SubMode!="none")ctx.Render(p.Description.Blocks(i));ctx.SubTail(p,false);}else ctx.Render(p.Description.Blocks(i));ctx.Finish();}catch(Exception ex){throw WordDiagnostics.At(DescriptionRules.Titles[i],ex);}}}finally{try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}}
    public static string Preview(PosData p,Layout layout,int section){string template=Path.Combine(layout.Templates,"POS_Modello.docx");var errors=CheckAnchors(template);if(errors.Count>0)throw new InvalidDataException(string.Join("\n",errors));string folder=Path.Combine(Path.GetDirectoryName(layout.State)!,"Anteprime");Directory.CreateDirectory(folder);string output=Path.Combine(folder,"Descrizione_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N")[..6]+".docx");string temp=Path.Combine(folder,"myrtha-preview-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);dynamic? app=null;dynamic? source=null;dynamic? doc=null;string phase="Avvio di Microsoft Word per anteprima";
        try{var type=Type.GetTypeFromProgID("Word.Application")??throw new InvalidOperationException("Microsoft Word desktop non disponibile.");app=Activator.CreateInstance(type)!;app.Visible=false;app.ScreenUpdating=false;app.DisplayAlerts=0;app.AutomationSecurity=3;phase="Apertura modello anteprima";source=app.Documents.Open(FileName:template,ReadOnly:true,AddToRecentFiles:false,Visible:false);dynamic original=Find(source,Token(section));dynamic ps=original.Sections[1].PageSetup;phase="Creazione documento anteprima";doc=app.Documents.Add();dynamic setup=doc.PageSetup;setup.PageWidth=ps.PageWidth;setup.PageHeight=ps.PageHeight;setup.LeftMargin=ps.LeftMargin;setup.RightMargin=ps.RightMargin;setup.TopMargin=ps.TopMargin;setup.BottomMargin=ps.BottomMargin;setup.Gutter=ps.Gutter;dynamic body=doc.Content;body.Text=DescriptionRules.Titles[section]+"\r"+Token(section)+"\r";dynamic head=doc.Paragraphs[1].Range;head.Font.Bold=-1;head.Font.Size=14;head.ParagraphFormat.KeepWithNext=-1;dynamic anchor=Find(doc,Token(section));anchor.Font.Name=original.Font.Name;anchor.Font.Size=original.Font.Size;phase="Impaginazione anteprima: "+DescriptionRules.Titles[section];var context=new RenderContext(doc,Token(section),temp);if(section==2){context.Declare(p);if(p.Description.SubMode!="none")context.Render(p.Description.Blocks(section));context.SubTail(p,true);}else context.Render(p.Description.Blocks(section));context.Finish();phase="Salvataggio anteprima DOCX";doc.Repaginate();doc.SaveAs2(FileName:output,FileFormat:12);return output;
        }catch(Exception ex){throw WordDiagnostics.At(phase,ex);}finally{if(doc!=null)try{doc.Close(SaveChanges:0);}catch{}if(source!=null)try{source.Close(SaveChanges:0);}catch{}if(app!=null){try{app.Quit(SaveChanges:0);}catch{}try{Marshal.FinalReleaseComObject(app);}catch{}}try{Directory.Delete(temp,true);}catch(IOException){}catch(UnauthorizedAccessException){}}}
}
