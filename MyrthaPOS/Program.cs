using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal static class Program
{
    [STAThread] static void Main(string[] args){ApplicationConfiguration.Initialize();try{Application.Run(new MainForm());}catch(Exception e){MessageBox.Show(e.Message,"Myrtha POS",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
}
internal sealed class MainForm:Form
{
    readonly Layout layout=new(AppContext.BaseDirectory); PosData model=PosData.Empty();
    readonly TabControl tabs=new(){Dock=DockStyle.Fill,Font=new Font("Segoe UI",10),
        DrawMode=TabDrawMode.OwnerDrawFixed,SizeMode=TabSizeMode.Fixed,ItemSize=new Size(145,40),
        Multiline=true,Padding=new Point(14,7),HotTrack=true};
    static readonly Dictionary<string,string> TabTitles=new(){
        ["Dati_Cantiere"]="Cantiere",["Dati_Sub"]="Subappaltatori",["Dati_Lavoratori"]="Lavoratori",
        ["Dati_Chimici"]="Prodotti chimici",["Schede"]="Lavorazioni",["Rubrica_DT"]="Rubrica DT",
        ["Rubrica_CC"]="Rubrica CC",["Rubrica_SUB"]="Rubrica SUB"};
    readonly Dictionary<string,Control> fields=new(); readonly Dictionary<string,DataGridView> grids=new();
    readonly ComboBox[] subs=new ComboBox[4]; readonly NumericUpDown count=new(){Minimum=0,Maximum=4,Width=90};
    readonly ToolStripStatusLabel status=new(){Spring=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly System.Windows.Forms.Timer timer=new(){Interval=1200}; bool loading=false; bool dirty=false;
    static readonly Color Navy=Color.FromArgb(20,54,72),Teal=Color.FromArgb(0,125,158),Bg=Color.FromArgb(237,243,246);
    static readonly string[] Labels={"Nome cantiere","Via / indirizzo","CAP e città","Data POS","Revisione","Direttore tecnico di cantiere","Telefono DT","Email DT","Capocantiere","Telefono CC","Email CC","Committente","RUP / Responsabile lavori","Indirizzo RUP/RL","Telefono RUP/RL","Email RUP/RL","CSP","Partita IVA CSP","Indirizzo CSP","Email CSP","Telefono CSP","CSE","Partita IVA CSE","Indirizzo CSE","Email CSE","Telefono CSE","Importo lavori (€)","Oneri sicurezza (€)","Inizio lavori","Durata presunta (gg)","Fine lavori","Numero massimo lavoratori"};
    public MainForm(){Text="MyrthaPOS | Generatore di POS";MinimumSize=new Size(850,600);Size=new Size(1280,850);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);BackColor=Bg;layout.Ensure();if(File.Exists(layout.State))model=PosData.Load(layout.State);
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,BackColor=Bg};shell.RowStyles.Add(new RowStyle(SizeType.Absolute,64));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,62));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,27));Controls.Add(shell);
        var header=new Panel{Dock=DockStyle.Fill,BackColor=Navy,Margin=Padding.Empty,Padding=new Padding(18,0,16,0)};
        var heading=new Label{Dock=DockStyle.Fill,Text="MyrthaPOS | Generatore di POS",ForeColor=Color.White,Font=new Font("Segoe UI",19,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
        var version=new Label{Dock=DockStyle.Right,Width=110,Text="BETA 0.2",ForeColor=Color.FromArgb(198,213,225),TextAlign=ContentAlignment.MiddleRight};
        header.Controls.Add(heading);header.Controls.Add(version);shell.Controls.Add(header,0,0);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(10,8,0,0),WrapContents=false,AutoScroll=true,Margin=Padding.Empty,BackColor=Color.FromArgb(232,240,243)};shell.Controls.Add(bar,0,1);
        AddButton(bar,"Importa Excel",Import,icon:"excel");AddButton(bar,"Azzera dati cantiere",Reset,icon:"erase");AddButton(bar,"Genera POS Word",Generate,true,"word");AddButton(bar,"Apri cartella POS",()=>OpenFolder(layout.Output),icon:"folder");
        tabs.DrawItem+=DrawTab;tabs.SelectedIndexChanged+=(s,e)=>tabs.Invalidate();
        tabs.Margin=new Padding(10,4,10,5);shell.Controls.Add(tabs,0,2);
        var strip=new StatusStrip{Dock=DockStyle.Fill,SizingGrip=false,BackColor=Bg,ForeColor=Color.FromArgb(84,112,128)};strip.Items.Add(status);strip.Items.Add(new ToolStripStatusLabel("MyrthaPOS Beta 0.2"));shell.Controls.Add(strip,0,3);
        BuildSite();BuildSubs();BuildGrid("Dati_Lavoratori",new[]{"Lavoratore","Mansione","Presente","Addetti emergenze"},new[]{2,3},"Seleziona i lavoratori presenti e gli addetti alle emergenze.");BuildGrid("Dati_Chimici",new[]{"Sostanza","Produttore","Utilizzo","Seleziona"},new[]{3},"Seleziona i prodotti effettivamente utilizzati.");BuildGrid("Schede",new[]{"Seleziona","Nome file Word","Ordine","Titolo scheda"},new[]{0},"Seleziona e ordina le schede. Doppio clic sul nome file per sceglierlo dalla cartella.",true);
        BuildGrid("Rubrica_DT",new[]{"Nome DT","Telefono","Email"},Array.Empty<int>(),"Rubrica dei direttori tecnici di cantiere.");BuildGrid("Rubrica_CC",new[]{"Nome CC","Telefono","Email"},Array.Empty<int>(),"Rubrica dei capicantiere.");BuildGrid("Rubrica_SUB",new[]{"SUB","IND_SUB","CITTA_SUB","T_SUB","E_SUB","IVA_SUB","DL_SUB","RSPP_SUB","MC_SUB","RLS_SUB"},Array.Empty<int>(),"Rubrica subappaltatori (stesse colonne del file Excel).");
        Populate();timer.Tick+=(s,e)=>{if(dirty&&!grids.Values.Any(g=>g.IsCurrentCellInEditMode))Save(false);};timer.Start();tabs.Selecting+=(s,e)=>{if(!loading){Snapshot();RefreshChoices();Save(false);}};FormClosing+=(s,e)=>{if(!Save(true)){e.Cancel=true;}};
        status.Text=File.Exists(layout.State)?"Archivio locale pronto":"Prima apertura: importa il tuo Generatore_POS.xlsm.";
    }
    void DrawTab(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=tabs.TabPages.Count)return;
        var r=tabs.GetTabRect(e.Index);r.Inflate(-3,-3);if(r.Width<=0||r.Height<=0)return;
        bool selected=e.Index==tabs.SelectedIndex;
        using var fill=new SolidBrush(selected?Teal:Color.White);
        using var outline=new Pen(Color.FromArgb(147,178,191));
        e.Graphics.FillRectangle(fill,r);e.Graphics.DrawRectangle(outline,r.X,r.Y,r.Width-1,r.Height-1);
        using var font=new Font(tabs.Font,selected?FontStyle.Bold:FontStyle.Regular);
        TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,font,r,selected?Color.White:Navy,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    }
    static Bitmap ToolbarIcon(string icon,Color color){
        var image=new Bitmap(20,20);using var g=Graphics.FromImage(image);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var pen=new Pen(color,1.5f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        switch(icon){
            case "excel":g.DrawRectangle(pen,3,2,14,16);g.DrawLine(pen,3,7,17,7);g.DrawLine(pen,3,12,17,12);g.DrawLine(pen,10,7,10,18);break;
            case "erase":g.DrawPolygon(pen,new[]{new Point(2,12),new Point(10,3),new Point(18,10),new Point(11,17),new Point(7,17)});g.DrawLine(pen,6,8,14,15);g.DrawLine(pen,11,17,19,17);break;
            case "word":g.DrawPolygon(pen,new[]{new Point(4,2),new Point(12,2),new Point(17,7),new Point(17,18),new Point(4,18)});g.DrawLines(pen,new[]{new Point(12,2),new Point(12,7),new Point(17,7)});g.DrawLine(pen,7,11,14,11);g.DrawLine(pen,7,14,14,14);break;
            case "folder":g.DrawLines(pen,new[]{new Point(2,16),new Point(2,4),new Point(8,4),new Point(10,7),new Point(18,7),new Point(18,9)});g.DrawPolygon(pen,new[]{new Point(2,16),new Point(5,9),new Point(19,9),new Point(16,16)});break;
        }return image;
    }
    void AddButton(FlowLayoutPanel p,string name,Action action,bool primary=false,string icon=""){
        var b=new Button{Text=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(0,40),Padding=new Padding(10,5,10,5),FlatStyle=FlatStyle.Flat,BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Navy,Margin=new Padding(4)};
        b.FlatAppearance.BorderColor=Color.FromArgb(123,171,188);
        if(icon.Length>0){b.Image=ToolbarIcon(icon,b.ForeColor);b.TextImageRelation=TextImageRelation.ImageBeforeText;b.ImageAlign=ContentAlignment.MiddleLeft;b.TextAlign=ContentAlignment.MiddleCenter;}
        b.Click+=(s,e)=>{try{action();}catch(Exception ex){Error(ex.Message);}};p.Controls.Add(b);
    }
    TabPage Page(string name,string help){var t=new TabPage(TabTitles[name]){Name=name,BackColor=Bg,Padding=new Padding(12)};var l=new Label{Text=help,Dock=DockStyle.Top,Height=42,ForeColor=Navy,Font=new Font("Segoe UI",12,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};t.Controls.Add(l);tabs.TabPages.Add(t);return t;}
    void BuildSite(){var page=Page("Dati_Cantiere","Anagrafica del cantiere");
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White,Padding=new Padding(8)};
        const int rowHeight=44;
        // Explicit RowCount and height avoid TableLayoutPanel compressing absolute rows in an AutoSize container.
        var table=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=false,ColumnCount=2,RowCount=PosData.Keys.Length,Height=PosData.Keys.Length*rowHeight+20,Padding=new Padding(10),BackColor=Color.White,GrowStyle=TableLayoutPanelGrowStyle.FixedSize};
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,280));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<PosData.Keys.Length;i++)table.RowStyles.Add(new RowStyle(SizeType.Absolute,rowHeight));
        scroll.Controls.Add(table);page.Controls.Add(scroll);scroll.BringToFront();
        for(int i=0;i<PosData.Keys.Length;i++){
            string key=PosData.Keys[i];var lab=new Label{Text=Labels[i],AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(6,0,8,0),ForeColor=Navy};Control control;
            if(key is "NOME_DT" or "NOME_CC"){var cb=new ComboBox{DropDownStyle=ComboBoxStyle.DropDown,Anchor=AnchorStyles.Left|AnchorStyles.Right,Font=new Font("Segoe UI",11)};cb.TextChanged+=(s,e)=>{Mark();if(!loading)UpdateContact(key.EndsWith("DT")?"DT":"CC");};control=cb;}
            else{bool readOnly=key is "TEL_DT" or "EMAIL_DT" or "TEL_CC" or "EMAIL_CC";var text=new TextBox{Anchor=AnchorStyles.Left|AnchorStyles.Right,Font=new Font("Segoe UI",11),ReadOnly=readOnly,BackColor=readOnly?Color.FromArgb(237,241,243):Color.White,ForeColor=Navy};text.TextChanged+=(s,e)=>Mark();control=text;}
            control.Margin=new Padding(4,6,12,6);fields[key]=control;table.Controls.Add(lab,0,i);table.Controls.Add(control,1,i);
        }
    }
    void BuildSubs(){var p=Page("Dati_Sub","Indica il numero di subappaltatori (0–4) e selezionali dalla rubrica.");var t=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(12)};t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));p.Controls.Add(t);t.BringToFront();t.Controls.Add(new Label{Text="Numero subappaltatori",AutoSize=true},0,0);t.Controls.Add(count,1,0);count.ValueChanged+=(s,e)=>{EnableSubs();Mark();};for(int i=0;i<4;i++){t.Controls.Add(new Label{Text=$"Subappaltatore {i+1}",AutoSize=true,Margin=new Padding(3,10,3,3)},0,i+1);var cb=new ComboBox{DropDownStyle=ComboBoxStyle.DropDown,Anchor=AnchorStyles.Left|AnchorStyles.Right,Margin=new Padding(3,6,3,6)};cb.TextChanged+=(s,e)=>Mark();subs[i]=cb;t.Controls.Add(cb,1,i+1);}}
    void BuildGrid(string name,string[] columns,int[] checks,string help,bool job=false){var p=Page(name,help);var g=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AllowUserToAddRows=true,AllowUserToDeleteRows=true,RowHeadersWidth=30,SelectionMode=DataGridViewSelectionMode.CellSelect,MultiSelect=false,EditMode=DataGridViewEditMode.EditOnEnter,RowTemplate={Height=31},EnableHeadersVisualStyles=false};g.ColumnHeadersDefaultCellStyle.BackColor=Navy;g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersHeight=34;g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(246,249,250);g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(220,237,245);g.DefaultCellStyle.SelectionForeColor=Navy;
        for(int i=0;i<columns.Length;i++){DataGridViewColumn c=checks.Contains(i)?new DataGridViewCheckBoxColumn{ThreeState=false}:new DataGridViewTextBoxColumn();c.Name="c"+i;c.HeaderText=columns[i];c.FillWeight=checks.Contains(i)?50:100;if(job&&i==1)c.FillWeight=170;if(job&&i==2)c.FillWeight=50;if(name=="Rubrica_SUB")c.MinimumWidth=95;g.Columns.Add(c);}p.Controls.Add(g);g.BringToFront();grids[name]=g;
        g.CurrentCellDirtyStateChanged+=(s,e)=>{if(g.IsCurrentCellDirty&&g.CurrentCell is DataGridViewCheckBoxCell)g.CommitEdit(DataGridViewDataErrorContexts.Commit);};g.CellValueChanged+=(s,e)=>{if(!loading&&name=="Dati_Lavoratori"&&e.RowIndex>=0&&e.ColumnIndex>=2){var row=g.Rows[e.RowIndex];if(!PosData.Yes(Convert.ToString(row.Cells[2].Value))){if(row.Cells[3].Value is true)row.Cells[3].Value=false;}}Mark();};g.RowsAdded+=(s,e)=>Mark();g.RowsRemoved+=(s,e)=>Mark();g.CellEndEdit+=(s,e)=>Mark();g.DataError+=(s,e)=>{e.ThrowException=false;};
        if(job){g.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex!=1)return;using var dialog=new OpenFileDialog{InitialDirectory=layout.Sheets,Filter="Schede Word (*.docx)|*.docx",Title="Seleziona scheda di lavorazione"};if(dialog.ShowDialog()!=DialogResult.OK)return;if(!string.Equals(Path.GetDirectoryName(dialog.FileName),layout.Sheets.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)){MessageBox.Show("Copia prima il file nella cartella Schede_lavorazione.");return;}g.Rows[e.RowIndex].Cells[1].Value=Path.GetFileName(dialog.FileName);if(string.IsNullOrWhiteSpace(Convert.ToString(g.Rows[e.RowIndex].Cells[2].Value)))g.Rows[e.RowIndex].Cells[2].Value=((e.RowIndex+1)*10).ToString();if(string.IsNullOrWhiteSpace(Convert.ToString(g.Rows[e.RowIndex].Cells[3].Value)))g.Rows[e.RowIndex].Cells[3].Value=Path.GetFileNameWithoutExtension(dialog.FileName);Mark();};}
    }
    void UpdateContact(string suffix){var rows=Rows("Rubrica_"+suffix,0);var r=rows.FirstOrDefault(x=>string.Equals(x[0],fields["NOME_"+suffix].Text,StringComparison.OrdinalIgnoreCase));fields["TEL_"+suffix].Text=r==null?"":r[1];fields["EMAIL_"+suffix].Text=r==null?"":r[2];}
    void EnableSubs(){for(int i=0;i<4;i++)if(subs[i]!=null)subs[i].Enabled=i<count.Value;}
    void Mark(){if(!loading){dirty=true;status.Text="Modifiche da salvare…";}}
    void LoadGrid(string name,List<string[]> rows){var g=grids[name];g.Rows.Clear();foreach(var row in rows){object[] values=Enumerable.Range(0,g.Columns.Count).Select(i=>g.Columns[i] is DataGridViewCheckBoxColumn?(object)PosData.Yes(PosData.Cell(row,i)):PosData.Cell(row,i)).ToArray();g.Rows.Add(values);}}
    void Choices(ComboBox cb,IEnumerable<string> names){var text=cb.Text;cb.Items.Clear();foreach(var n in names.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))cb.Items.Add(n);cb.Text=text;}
    void RefreshChoices(){bool old=loading;loading=true;Choices((ComboBox)fields["NOME_DT"],model.DT.Select(x=>x[0]));Choices((ComboBox)fields["NOME_CC"],model.CC.Select(x=>x[0]));foreach(var cb in subs)Choices(cb,model.SubDirectory.Select(x=>x[0]));UpdateContact("DT");UpdateContact("CC");loading=old;}
    void Populate(){loading=true;LoadGrid("Dati_Lavoratori",model.Workers);LoadGrid("Dati_Chimici",model.Chemicals);LoadGrid("Schede",model.Jobs);LoadGrid("Rubrica_DT",model.DT);LoadGrid("Rubrica_CC",model.CC);LoadGrid("Rubrica_SUB",model.SubDirectory);foreach(var key in PosData.Keys)fields[key].Text=model.Get(key);count.Value=Math.Clamp(model.SubCount,0,4);for(int i=0;i<4;i++)subs[i].Text=model.Subs.ElementAtOrDefault(i)??"";RefreshChoices();EnableSubs();loading=false;dirty=false;}
    List<string[]> Rows(string name,int required){var g=grids[name];var list=new List<string[]>();foreach(DataGridViewRow row in g.Rows){if(row.IsNewRow)continue;var cells=Enumerable.Range(0,g.Columns.Count).Select(i=>row.Cells[i] is DataGridViewCheckBoxCell?(PosData.Yes(Convert.ToString(row.Cells[i].Value))?"1":"0"):(Convert.ToString(row.Cells[i].Value)??"").Trim()).ToArray();if(!string.IsNullOrWhiteSpace(cells[required]))list.Add(cells);}return list;}
    void Snapshot(){foreach(var g in grids.Values)g.EndEdit();foreach(var key in PosData.Keys)model.Fields[key]=fields[key].Text;model.SubCount=(int)count.Value;model.Subs=subs.Select(x=>x.Text.Trim()).ToArray();model.Workers=Rows("Dati_Lavoratori",0);model.Chemicals=Rows("Dati_Chimici",0);model.Jobs=Rows("Schede",1);model.DT=Rows("Rubrica_DT",0);model.CC=Rows("Rubrica_CC",0);model.SubDirectory=Rows("Rubrica_SUB",0);model.Lookup();}
    bool Save(bool show){try{Snapshot();model.Save(layout.State);dirty=false;status.Text="Salvato localmente alle "+DateTime.Now.ToString("HH:mm:ss");return true;}catch(Exception ex){status.Text="Salvataggio non riuscito: "+ex.Message;if(show)Error(ex.Message);return false;}}
    void Import(){using var d=new OpenFileDialog{Filter="Excel con macro (*.xlsm)|*.xlsm|Excel (*.xlsx)|*.xlsx",Title="Seleziona il tuo Generatore_POS.xlsm",InitialDirectory=layout.Root};if(d.ShowDialog()!=DialogResult.OK)return;if(MessageBox.Show("Importare tutti gli otto fogli? I dati dell'applicazione saranno sostituiti; il file Excel originale non verrà modificato.","Importa Excel",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;var imported=ExcelImport.Read(d.FileName);if(File.Exists(layout.State))File.Copy(layout.State,layout.State+".bak",true);model=imported;Populate();Save(true);MessageBox.Show("Importazione completata. Verifica le selezioni prima di generare.","Myrtha POS");}
    void Reset(){if(MessageBox.Show("Cancellare soltanto i dati del cantiere, come nel VBA originale? Le rubriche e le altre selezioni resteranno invariate.","Azzera",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;loading=true;foreach(var field in fields.Values)field.Text="";loading=false;Mark();Save(true);}
    void ShowGenerationErrors(List<string> errors){
        using var dialog=new Form{Text="Impossibile generare il POS",StartPosition=FormStartPosition.CenterParent,Size=new Size(680,390),MinimumSize=new Size(500,290),BackColor=Bg,Font=Font,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(16)};
        body.RowStyles.Add(new RowStyle(SizeType.Absolute,48));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,58));dialog.Controls.Add(body);
        body.Controls.Add(new Label{Text="Correggi i seguenti problemi prima di generare il POS:",Dock=DockStyle.Fill,ForeColor=Navy,Font=new Font("Segoe UI",12,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0);
        body.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,ForeColor=Navy,Text=string.Join(Environment.NewLine+Environment.NewLine,errors)},0,1);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,5,0,0)};body.Controls.Add(actions,0,2);
        AddButton(actions,"Chiudi",()=>dialog.Close(),true);AddButton(actions,"Apri cartella schede",()=>OpenFolder(layout.Sheets),icon:"folder");dialog.ShowDialog(this);
    }
    void Generate(){if(!Save(true))return;var errors=WordEngine.Check(model,layout);if(errors.Count>0){ShowGenerationErrors(errors);return;}if(MessageBox.Show("Generare il Word con il modello e le schede presenti nella cartella? Il risultato deve essere verificato prima dell'uso.","Genera POS",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;UseWaitCursor=true;try{string path=WordEngine.Generate(model,layout);status.Text="Documento generato: "+Path.GetFileName(path);if(MessageBox.Show("Documento generato:\n"+path+"\n\nAprirlo ora in Word?", "Myrtha POS",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}finally{UseWaitCursor=false;}}
    static void OpenFolder(string p)=>Process.Start(new ProcessStartInfo(p){UseShellExecute=true});
    static void Error(string s)=>MessageBox.Show(s,"Myrtha POS",MessageBoxButtons.OK,MessageBoxIcon.Warning);
}
