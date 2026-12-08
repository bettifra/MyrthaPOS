using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal sealed partial class MainForm
{
    void BuildDescription(){
        var page=Page(DescriptionRules.Page,"Descrizione dei lavori, attività oggetto dell’appalto e subappalto");
        descriptionEditor=new DescriptionEditor(()=>model,Mark,()=>SubCount,()=>subs.Take(SubCount).Where(c=>c!=null&&!string.IsNullOrWhiteSpace(c.Text)).Select(c=>c.Text).ToArray(),PreviewDescription,()=>ShowPage("Dati_Sub"));
        page.Controls.Add(descriptionEditor);descriptionEditor.BringToFront();
    }
    async void PreviewDescription(int section){
        if(previewRunning||generating)return;
        if(section==2&&DescriptionRules.Declaration(model.Description.SubMode).Length==0){Error("Dichiara prima la modalità di subappalto.");return;}
        try{
            Snapshot();var snapshot=model.Clone(false);previewRunning=true;status.Text="Anteprima Word in elaborazione…";
            var completion=new System.Threading.Tasks.TaskCompletionSource<string>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new Thread(()=>{try{completion.SetResult(DescriptionWord.Preview(snapshot,layout,section));}catch(Exception ex){completion.SetException(ex);}}){IsBackground=true};worker.SetApartmentState(ApartmentState.STA);worker.Start();
            string path=await completion.Task;status.Text="Anteprima Word pronta";Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        }catch(Exception ex){status.Text="Anteprima Word non riuscita";Error(WordDiagnostics.Report(layout,"Anteprima Word",ex));}finally{previewRunning=false;}
    }
    // Controllo leggero della bozza in memoria, senza leggere Word o scrivere sulla USB.
    void RefreshValidationIndicators(){
        if(loading||generating||fields.Count!=PosData.Keys.Length||!grids.ContainsKey("Schede"))return;
        validationPending=false;var data=PosData.Empty();foreach(var key in PosData.Keys)data.Fields[key]=fields[key].Text;
        data.Workers=Rows("Dati_Lavoratori",0);data.Personnel=model.Personnel;data.Jobs=Rows("Schede",1);data.CspEqualsCse=coordinatorsLinked;data.SubCount=SubCount;data.Subs=subs.Select(x=>x.Text.Trim()).ToArray();data.SubDirectory=model.SubDirectory;data.Description=model.Description;
        var issues=PosValidation.Check(data);
        int descriptionIssues=issues.Count(x=>x.Page==DescriptionRules.Page);SetCounter(DescriptionRules.Page,descriptionIssues==0?"Dati completi":descriptionIssues+" da completare");
        int site=issues.Where(x=>x.Page=="Dati_Cantiere").Select(x=>x.Key).Distinct().Count();SetCounter("Dati_Cantiere",site==0?"Dati completi":site+" da completare");
        int workers=data.Workers.Count(x=>PosData.Yes(PosData.Cell(x,2))),wi=issues.Count(x=>x.Page=="Dati_Lavoratori");SetCounter("Dati_Lavoratori",workers+" presenti"+(wi>0?" · verifica":""));
        int jobs=data.Jobs.Count(j=>PosData.Yes(PosData.Cell(j,0)));SetCounter("Schede",jobs==0?"0 · da selezionare":jobs+" selezionate");
        if(issues.Any(x=>x.Page=="Dati_Sub"))SetCounter("Dati_Sub","Verifica imprese");else RefreshSubCounter();
        if(validationAttempted)foreach(var kv in fieldLabels){bool invalid=issues.Any(x=>x.Key==kv.Key);kv.Value.ForeColor=invalid?InvalidColor:Navy;if(fieldFrames.TryGetValue(kv.Key,out var frame)){var color=invalid?InvalidColor:Color.FromArgb(181,197,206);if(frame.BorderColor!=color){frame.BorderColor=color;frame.Invalidate();}}}
    }
    void ShowGenerationErrors(List<PosIssue> errors){
        var area=Screen.FromControl(this).WorkingArea;
        using var dialog=new Form{Text="Impossibile generare il POS",StartPosition=FormStartPosition.CenterParent,Size=new Size(Math.Min(900,area.Width-20),Math.Min(640,area.Height-20)),MinimumSize=new Size(Math.Min(500,area.Width-20),Math.Min(350,area.Height-20)),BackColor=Bg,Font=Font,ShowInTaskbar=false,MinimizeBox=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(74,Font.Height*3+12)));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,62));dialog.Controls.Add(body);
        body.Controls.Add(new Label{Text=errors.Count+" errori bloccanti · Completa le informazioni mancanti.\nSeleziona un errore e premi Correggi.",Dock=DockStyle.Fill,ForeColor=InvalidColor,Font=UiTheme.Font(13,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0);
        var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White};UiTheme.StyleGrid(g);g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Scheda",FillWeight=25,SortMode=DataGridViewColumnSortMode.NotSortable});g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Dato da correggere",FillWeight=75,SortMode=DataGridViewColumnSortMode.NotSortable});body.Controls.Add(g,0,1);
        foreach(var issue in errors){int i=g.Rows.Add(TabTitles.TryGetValue(issue.Page,out var title)?title:"Modello Word",issue.Message);g.Rows[i].Tag=issue;}
        PosIssue? target=null;void Correct(){if(g.CurrentRow?.Tag is PosIssue issue){target=issue;dialog.Close();}}g.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)Correct();};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};body.Controls.Add(actions,0,2);AddButton(actions,"Correggi",Correct,true,height:44);AddButton(actions,"Chiudi",()=>dialog.Close(),height:44);dialog.ShowDialog(this);
        if(target!=null){if(pages.ContainsKey(target.Page)){ShowPage(target.Page);if(target.Page==DescriptionRules.Page)descriptionEditor?.GoTo(target.Key);else if(target.Key is "TEL_DT" or "EMAIL_DT" or "TEL_CC" or "EMAIL_CC"){ShowPage("Rubrica_PERSONALE");string group=target.Key.EndsWith("DT",StringComparison.Ordinal)?"DT":"CC";var w=model.Workers.FirstOrDefault(x=>PosData.Yes(PosData.Cell(x,2))&&WorkerGroup(PosData.Cell(x,1))==group);if(w!=null){var people=grids["Rubrica_PERSONALE"];var row=people.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>Equals(r.Tag,PosData.Cell(w,4)));if(row!=null){people.CurrentCell=row.Cells[target.Key.StartsWith("TEL",StringComparison.Ordinal)?1:2];people.Focus();}}}else if(revealFields.TryGetValue(target.Key,out var reveal))reveal();}else OpenFolder(layout.Templates);}
    }
    void Generate(){
        if(generating||previewRunning){if(previewRunning)Error("Attendi il completamento dell’anteprima Word prima di generare il POS.");return;}
        if(grids.TryGetValue(active,out var editing)&&!editing.EndEdit())return;
        CompactDynamic("Dati_Chimici");
        if(!Save(true))return;
        var issues=PosValidation.Check(model);issues.AddRange(DescriptionRules.CheckMedia(model));
        foreach(var error in WordEngine.Check(model,layout)){if(issues.Any(x=>x.Message==error))continue;string page=error.StartsWith("Subappaltatore",StringComparison.OrdinalIgnoreCase)||error.StartsWith("Seleziona il subappaltatore",StringComparison.OrdinalIgnoreCase)||error.StartsWith("Numero subappaltatori",StringComparison.OrdinalIgnoreCase)?"Dati_Sub":error.StartsWith("Scheda",StringComparison.OrdinalIgnoreCase)||error.StartsWith("Nome scheda",StringComparison.OrdinalIgnoreCase)||error.StartsWith("Ordine",StringComparison.OrdinalIgnoreCase)||error.StartsWith("Seleziona almeno una scheda",StringComparison.OrdinalIgnoreCase)?"Schede":"";issues.Add(new(page,"",error));}
        if(TryWorkDate(model.Get("DATA"),out var posDate))model.Fields["DATA"]=posDate.ToString("dd/MM/yyyy",Italian);
        foreach(var key in new[]{"I_LAV","F_LAV"})if(TryWorkDate(model.Get(key),out var date))model.Fields[key]=date.ToString("dd/MM/yyyy",Italian);
        if(model.ProjectId.Length>0){var entry=PosArchive.Scan(layout).FirstOrDefault(x=>x.Project.Id==model.ProjectId);if(entry==null)issues.Add(new("Dati_Cantiere","NOME_CANTIERE","Cantiere archiviato non trovato. Ripristina la cartella originale."));else{var previous=entry.Project.Revisions.Last();if(TryWorkDate(previous.Date,out var previousDate)&&TryWorkDate(model.Get("DATA"),out var currentDate)&&currentDate<previousDate)issues.Add(new("Dati_Cantiere","DATA","Data POS: non può precedere la data dell’ultima revisione archiviata."));if(PosArchive.TryRevision(model.Get("REVISIONE"),out int n)&&n<=previous.Number)issues.Add(new("Dati_Cantiere","REVISIONE","Numero revisione: deve essere successivo all’ultima revisione archiviata."));}}
        validationAttempted=true;RefreshValidationIndicators();if(issues.Count>0){foreach(var issue in issues)if(fieldLabels.TryGetValue(issue.Key,out var label)){label.ForeColor=InvalidColor;fieldFrames[issue.Key].BorderColor=InvalidColor;fieldFrames[issue.Key].Invalidate();}ShowGenerationErrors(issues);return;}
        var warnings=DescriptionRules.Warnings(model);
        string message="Generare il Word con il modello e le schede presenti nella cartella? Il risultato deve essere verificato prima dell'uso.";
        if(warnings.Count>0)message+="\n\nAvvisi (non bloccanti):\n"+string.Join("\n",warnings);
        if(MessageBox.Show(message,"Genera POS",MessageBoxButtons.YesNo, warnings.Count>0?MessageBoxIcon.Warning:MessageBoxIcon.Question)!=DialogResult.Yes)return;
        string path=GenerateWithProgress();
        loading=true;fields["REVISIONE"].Text=model.Get("REVISIONE");loading=false;RefreshProjectHeader();Mark();
        if(!Save(true))MessageBox.Show(this,"POS archiviato. Il salvataggio della bozza non è riuscito: recuperala da Archivio POS.","Archivio POS",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        status.Text="Documento generato: "+Path.GetFileName(path);
        if(MessageBox.Show("Documento generato:\n"+path+"\n\nAprirlo ora in Word?", "Myrtha POS",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    string GenerateWithProgress(){
        // Tutte le chiamate COM Word restano su un unico thread STA; l'interfaccia resta sul thread UI.
        var snapshot=model;string? output=null;Exception? failure=null;bool finished=false;
        using var dialog=new Form{Text="MyrthaPOS - Generazione POS",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.None,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,ControlBox=false,BackColor=Bg,Font=Font};
        int Scale(int n)=>(int)Math.Ceiling(n*Math.Max(1f,DeviceDpi/96f));
        using var titleFont=new Font("Segoe UI",15,FontStyle.Bold);
        using var noteFont=UiTheme.Font(12);
        int iconHeight=Scale(104),titleHeight=Math.Max(Scale(45),titleFont.Height*2+8),noteHeight=Math.Max(Scale(40),noteFont.Height*2+8),barHeight=Scale(28),footerHeight=Math.Max(Scale(40),noteFont.Height*2+8),pad=Scale(16);
        var work=Screen.FromControl(this).WorkingArea;
        dialog.ClientSize=new Size(Math.Min(Scale(460),work.Width-40),iconHeight+titleHeight+noteHeight+barHeight+footerHeight+pad*2);
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(pad),BackColor=Color.White,Margin=Padding.Empty};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int h in new[]{iconHeight,titleHeight,noteHeight,barHeight,footerHeight})body.RowStyles.Add(new RowStyle(SizeType.Absolute,h));dialog.Controls.Add(body);
        var hourglass=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty};body.Controls.Add(hourglass,0,0);
        double phase=0;
        hourglass.Paint+=(s,e)=>{
            var g=e.Graphics;var state=g.Save();try{
                g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(hourglass.ClientSize.Width/2f,hourglass.ClientSize.Height/2f);
                float size=Math.Min(Scale(74),Math.Min(hourglass.ClientSize.Width-10,hourglass.ClientSize.Height-10));g.ScaleTransform(size/80f,size/80f);
                // La clessidra si capovolge a ogni ciclo di caduta della sabbia.
                float rotation=phase<0.8?0:(float)((phase-0.8)/0.2*180);g.RotateTransform(rotation);
                using var navy=new SolidBrush(Navy);using var sand=new SolidBrush(Teal);using var pen=new Pen(Teal,3f){LineJoin=LineJoin.Round};
                g.FillRectangle(navy,-27,-37,54,7);g.FillRectangle(navy,-27,30,54,7);
                using var outline=new GraphicsPath();outline.AddBezier(-20,-30,-20,-14,-8,-6,0,0);outline.AddBezier(0,0,-8,6,-20,14,-20,30);outline.AddLine(-20,30,20,30);outline.AddBezier(20,30,20,14,8,6,0,0);outline.AddBezier(0,0,8,-6,20,-14,20,-30);outline.CloseFigure();g.DrawPath(pen,outline);
                float f=(float)Math.Min(1,phase/0.8);float topY=-24+18*f,bottomY=25-20*f;
                if(f<0.99f)g.FillPolygon(sand,new[]{new PointF(-15*(1-f),topY),new PointF(15*(1-f),topY),new PointF(0,-4)});
                g.FillPolygon(sand,new[]{new PointF(-15,27),new PointF(15,27),new PointF(0,bottomY)});if(f<0.99f)g.FillRectangle(sand,-1,0,2,18);
            }finally{g.Restore(state);}
        };
        body.Controls.Add(new Label{Text="Generazione POS in corso",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Navy,Font=titleFont,Margin=Padding.Empty},0,1);
        body.Controls.Add(new Label{Text="Creazione del documento Word...",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Navy,Font=noteFont,Margin=Padding.Empty},0,2);
        var progress=new ProgressBar{Dock=DockStyle.Fill,Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=30,Margin=new Padding(Scale(10),Scale(6),Scale(10),Scale(6))};body.Controls.Add(progress,0,3);
        body.Controls.Add(new Label{Text="Attendere il completamento dell'operazione.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.FromArgb(84,112,128),Font=noteFont,Margin=Padding.Empty},0,4);
        var completion=new System.Threading.Tasks.TaskCompletionSource<string>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        using var animation=new System.Windows.Forms.Timer{Interval=45};animation.Tick+=(s,e)=>{
            phase=(phase+0.018)%1;hourglass.Invalidate();
            if(completion.Task.IsCompleted){
                try{output=completion.Task.GetAwaiter().GetResult();}catch(Exception ex){failure=ex;}
                finished=true;animation.Stop();dialog.Close();
            }
        };
        dialog.FormClosing+=(s,e)=>{if(!finished)e.Cancel=true;};
        dialog.Shown+=(s,e)=>{
            animation.Start();
            try{
                var worker=new System.Threading.Thread(()=>{
                    try{completion.TrySetResult(PosArchive.Generate(snapshot,layout));}catch(Exception ex){completion.TrySetException(ex);}
                });
                worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
            }catch(Exception ex){failure=ex;finished=true;animation.Stop();dialog.Close();}
        };
        generating=true;timer.Stop();status.Text="Generazione POS in corso…";
        try{dialog.ShowDialog(this);}finally{animation.Stop();generating=false;timer.Start();}
        if(failure!=null){status.Text="Generazione POS non riuscita";throw new InvalidOperationException(WordDiagnostics.Report(layout,"Generazione POS",failure),failure);}
        return output??throw new InvalidOperationException("Il documento Word non è stato generato.");
    }
}
