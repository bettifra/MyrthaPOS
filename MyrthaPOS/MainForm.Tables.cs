using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal sealed partial class MainForm
{
    void FitWorkerColumns(){if(!grids.TryGetValue("Dati_Lavoratori",out var g))return;int width=WorkerRoles.Max(x=>TextRenderer.MeasureText(x,g.Font).Width)+Math.Max(44,SystemInformation.VerticalScrollBarWidth+26);g.Columns[1].MinimumWidth=width;g.Columns[1].Width=Math.Max(width,g.Columns[1].Width);if(g.Columns[1] is DataGridViewComboBoxColumn combo)combo.DropDownWidth=width;}
    static int ActionColumnWidth(DataGridView g)=>Math.Max((int)Math.Ceiling(68*Math.Max(1f,g.DeviceDpi/96f)),g.Font.Height*2+16);
    void BuildGrid(string name,string[] columns,int[] checks,string help,bool job=false){var p=Page(name,help);var g=new DataGridView{Dock=DockStyle.Fill,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=job?DataGridViewSelectionMode.FullRowSelect:DataGridViewSelectionMode.CellSelect,MultiSelect=false,EditMode=job?DataGridViewEditMode.EditOnKeystrokeOrF2:DataGridViewEditMode.EditOnEnter,RowTemplate={Height=46,MinimumHeight=46},EnableHeadersVisualStyles=false};
        UiTheme.StyleGrid(g);
        g.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleLeft;
        g.DefaultCellStyle.Padding=new Padding(4,5,4,5);g.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        g.ColumnHeadersDefaultCellStyle.BackColor=Navy;g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
        g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI",12,FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding=new Padding(4,5,4,5);g.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.True;
        g.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
        g.ColumnHeadersHeight=Math.Max(56,g.ColumnHeadersDefaultCellStyle.Font.Height*2+12);
        // Modalita di ridimensionamento gia utilizzata nella Beta 0.4.
        g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        g.AlternatingRowsDefaultCellStyle.BackColor=UiTheme.Alternate;g.DefaultCellStyle.SelectionBackColor=UiTheme.Selection;g.DefaultCellStyle.SelectionForeColor=Navy;
        if(IsRubric(name))UiTheme.StyleRubricGrid(g);
        bool dynamicTable=DynamicGrid(name),workers=name=="Dati_Lavoratori";
        for(int i=0;i<columns.Length;i++){
            DataGridViewColumn c=checks.Contains(i)?new DataGridViewCheckBoxColumn{ThreeState=false}:workers&&i==1?new DataGridViewComboBoxColumn{DisplayStyle=DataGridViewComboBoxDisplayStyle.ComboBox,FlatStyle=FlatStyle.Flat}:new DataGridViewTextBoxColumn();
            c.Name="c"+i;c.HeaderText=columns[i];c.FillWeight=checks.Contains(i)?50:100;if(checks.Contains(i))c.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;if(job){c.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;c.SortMode=DataGridViewColumnSortMode.NotSortable;if(i==2)c.Visible=false;if(i==1)c.ReadOnly=true;}if(name=="Rubrica_SUB")c.MinimumWidth=95;
            if(workers&&i==1){var combo=(DataGridViewComboBoxColumn)c;combo.Items.AddRange(WorkerRoles.Cast<object>().ToArray());int width=WorkerRoles.Max(x=>TextRenderer.MeasureText(x,g.Font).Width)+Math.Max(42,SystemInformation.VerticalScrollBarWidth+24);combo.DropDownWidth=width;combo.MinimumWidth=width;combo.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;combo.Width=width;}
            if(workers&&i==0)c.ReadOnly=true;
            if(workers&&i==0){c.MinimumWidth=180;c.FillWeight=100;}
            if(workers&&i>=2){c.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;c.Width=Math.Max(88,TextRenderer.MeasureText(columns[i],g.ColumnHeadersDefaultCellStyle.Font).Width+22);c.MinimumWidth=c.Width;}
            if(name=="Rubrica_PERSONALE"){c.MinimumWidth=i==2?250:i==0?200:150;c.FillWeight=i==2?150:100;}
            if(dynamicTable)c.SortMode=DataGridViewColumnSortMode.NotSortable;
            g.Columns.Add(c);
        }
        if(dynamicTable||job){var action=new DataGridViewButtonColumn{Name="action",HeaderText="",Text="",UseColumnTextForButtonValue=false,AutoSizeMode=DataGridViewAutoSizeColumnMode.None,Width=ActionColumnWidth(g),MinimumWidth=64,FlatStyle=FlatStyle.Flat,SortMode=DataGridViewColumnSortMode.NotSortable};g.Columns.Add(action);}
        if(job){
            g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
            g.Columns[1].DisplayIndex=0;g.Columns[3].DisplayIndex=1;g.Columns[2].DisplayIndex=2;g.Columns[0].DisplayIndex=3;g.Columns[4].DisplayIndex=4;
            g.Columns[0].HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleCenter;
            g.Columns[4].HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleCenter;
            g.Columns[0].Resizable=DataGridViewTriState.False;g.Columns[4].Resizable=DataGridViewTriState.False;
        }
        var frame=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(8),BackColor=Color.White};frame.Controls.Add(g);p.Controls.Add(frame);frame.BringToFront();grids[name]=g;
        if(dynamicTable||workers)BuildDynamicControls(p,g,name);if(workers)g.DpiChangedAfterParent+=(sender,e)=>FitWorkerColumns();
        g.CurrentCellDirtyStateChanged+=(s,e)=>{if(!loading&&!updatingDynamic&&g.IsCurrentCellDirty&&(g.CurrentCell is DataGridViewCheckBoxCell||g.CurrentCell is DataGridViewComboBoxCell))g.CommitEdit(DataGridViewDataErrorContexts.Commit);};
        g.CellValueChanged+=(s,e)=>{if(loading||updatingDynamic)return;if((dynamicTable||workers)&&e.RowIndex>=0&&e.RowIndex<g.Rows.Count&&e.ColumnIndex>=0&&e.ColumnIndex<(workers?4:DataColumns(name))){UpdateDynamicRow(name,g.Rows[e.RowIndex],e.ColumnIndex); }MarkGrid(name);};
        g.RowsAdded+=(s,e)=>{if(!updatingDynamic)MarkGrid(name);};g.RowsRemoved+=(s,e)=>{if(!updatingDynamic)MarkGrid(name);};g.DataError+=(s,e)=>{e.ThrowException=false;};
        var menu=new ContextMenuStrip();menu.Items.Add("Elimina riga",null,(s,e)=>{if(g.CurrentRow is {IsNewRow:false} row){if(dynamicTable){if(!IsDraft(row))DeleteDynamic(name,row);}else if(MessageBox.Show("Eliminare la riga selezionata?","Elimina riga",MessageBoxButtons.YesNo)==DialogResult.Yes)g.Rows.Remove(row);}});if(!workers&&!job)g.ContextMenuStrip=menu;else menu.Dispose();
        g.CellMouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right&&e.RowIndex>=0&&e.ColumnIndex>=0)g.CurrentCell=g.Rows[e.RowIndex].Cells[e.ColumnIndex];};
        if(name=="Dati_Chimici"){
            g.EditingControlShowing+=(s,e)=>{if(e.Control is TextBox tb)tb.CharacterCasing=g.CurrentCell is { ColumnIndex: >= 0 and < 2 }?CharacterCasing.Upper:CharacterCasing.Normal;};
            g.CellParsing+=(s,e)=>{if(e.ColumnIndex<2&&e.Value is string text){e.Value=text.ToUpperInvariant();e.ParsingApplied=true;}};
        }
        if(job)BuildJobToolbar(p,g);
    }
    void EnsureJobDraft(DataGridView g){
        if(g.Rows.Cast<DataGridViewRow>().Any(IsDraft))return;
        int i=g.Rows.Add(false,"","", "");var row=g.Rows[i];row.Tag=DraftRow;for(int c=0;c<4;c++)row.Cells[c].ReadOnly=true;
        row.Cells[4].ToolTipText="Aggiungi una scheda di lavorazione";g.InvalidateRow(i);
    }
    void RenumberJobs(DataGridView g){int order=10;foreach(DataGridViewRow row in g.Rows){if(IsDraft(row))continue;row.Cells[2].Value=order.ToString(CultureInfo.InvariantCulture);order+=10;}}
    void SelectJobRow(DataGridView g,DataGridViewRow row){if(row.DataGridView!=g||IsDraft(row))return;g.ClearSelection();g.CurrentCell=row.Cells[3];row.Selected=true;}
    string? PickJobFile(){
        using var dialog=new OpenFileDialog{InitialDirectory=layout.Sheets,Filter="Schede Word (*.docx)|*.docx",Title="Seleziona scheda di lavorazione",CheckFileExists=true};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return null;
        if(!string.Equals(Path.GetDirectoryName(dialog.FileName),layout.Sheets.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)){Error("Copia prima il file nella cartella Schede_lavorazione.");return null;}
        return Path.GetFileName(dialog.FileName);
    }
    void BuildJobToolbar(Panel page,DataGridView g){
        var tools=new FlowLayoutPanel{Dock=DockStyle.Top,WrapContents=true,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Bg,Padding=new Padding(0,0,0,4)};page.Controls.Add(tools);tools.SendToBack();
        var header=page.Controls.OfType<Label>().First();header.Text="Seleziona e ordina le lavorazioni previste. Doppio clic sul file per cambiarlo; sulla descrizione per modificarla.";
        header.Height=Math.Max(48,header.Font.Height*2+10);
        bool fitting=false;
        void FitColumns(){
            if(fitting||g.IsDisposed||g.ClientSize.Width<100)return;
            fitting=true;g.SuspendLayout();try{
                int Scale(int n)=>(int)Math.Ceiling(n*Math.Max(1f,g.DeviceDpi/96f));
                int Measure(int col,int minimum,int maximum){
                    int text=g.Rows.Cast<DataGridViewRow>().Where(r=>!IsDraft(r)).Select(r=>TextRenderer.MeasureText(CellText(r,col),g.Font).Width).DefaultIfEmpty(0).Max();
                    int head=TextRenderer.MeasureText(g.Columns[col].HeaderText,g.ColumnHeadersDefaultCellStyle.Font??g.Font).Width;
                    return Math.Clamp(Math.Max(text,head)+Scale(26),Scale(minimum),Scale(maximum));
                }
                int selection=Math.Max(Scale(88),TextRenderer.MeasureText("Seleziona",g.ColumnHeadersDefaultCellStyle.Font??g.Font).Width+Scale(20));
                int action=ActionColumnWidth(g),file=Measure(1,240,760),title=Measure(3,240,900);
                int available=g.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
                int extra=Math.Max(0,available-selection-action-file-title);
                foreach(var (col,w) in new[]{(0,selection),(1,file+extra/2),(3,title+extra-extra/2),(4,action)}){
                    g.Columns[col].MinimumWidth=col==0||col==4?w:Scale(140);g.Columns[col].Width=w;
                }
            }finally{g.ResumeLayout(true);fitting=false;}
        }
        fitJobColumns=FitColumns;g.ClientSizeChanged+=(s,e)=>FitColumns();g.DpiChangedAfterParent+=(s,e)=>FitColumns();
        void Move(int direction){
            if(!g.EndEdit()||g.CurrentRow is not { } current||IsDraft(current))return;
            int target=current.Index+direction;if(target<0||target>=g.Rows.Count||IsDraft(g.Rows[target]))return;
            var other=g.Rows[target];bool old=updatingDynamic;updatingDynamic=true;try{
                for(int i=0;i<4;i++){var value=current.Cells[i].Value;current.Cells[i].Value=other.Cells[i].Value;other.Cells[i].Value=value;}
                RenumberJobs(g);SelectJobRow(g,other);
            }finally{updatingDynamic=old;}MarkGrid("Schede");
        }
        void SelectAll(bool value){if(!g.EndEdit())return;bool old=updatingDynamic;updatingDynamic=true;try{foreach(DataGridViewRow row in g.Rows)if(!IsDraft(row)&&CellText(row,1).Length>0)row.Cells[0].Value=value;}finally{updatingDynamic=old;}MarkGrid("Schede");}
        bool Duplicate(string file,DataGridViewRow? except=null)=>g.Rows.Cast<DataGridViewRow>().Any(r=>!IsDraft(r)&&r!=except&&CellText(r,1).Equals(file,StringComparison.OrdinalIgnoreCase));
        void AddJob(){
            if(!g.EndEdit())return;
            string? file=PickJobFile();if(file==null)return;if(Duplicate(file)){Error("La scheda è già presente nell’elenco.");return;}
            using var dialog=new Form{Text="Aggiungi lavorazione",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.None,Font=Font,BackColor=Bg};
            var work=Screen.FromControl(this).WorkingArea;int w=Math.Min(work.Width-50,Math.Max(520,TextRenderer.MeasureText(file,Font).Width+60));
            dialog.ClientSize=new Size(w,Math.Max(245,Font.Height*7+90));
            var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(16),BackColor=Bg};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute,Font.Height+12));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Font.Height+20));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Font.Height+12));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(54,Font.Height+28)));
            body.Controls.Add(new Label{Text="Nome file Word",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy},0,0);
            body.Controls.Add(new TextBox{Text=file,ReadOnly=true,Dock=DockStyle.Fill,BackColor=Color.FromArgb(237,241,243)},0,1);
            body.Controls.Add(new Label{Text="Descrizione lavorazione",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy},0,2);
            var title=new TextBox{Text=Path.GetFileNameWithoutExtension(file),Dock=DockStyle.Top};body.Controls.Add(title,0,3);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty};body.Controls.Add(buttons,0,4);
            var accept=AddButton(buttons,"Aggiungi",()=>{if(string.IsNullOrWhiteSpace(title.Text)){title.Focus();return;}dialog.DialogResult=DialogResult.OK;},true,height:44);
            var cancel=AddButton(buttons,"Annulla",()=>dialog.DialogResult=DialogResult.Cancel,height:44);dialog.AcceptButton=accept;dialog.CancelButton=cancel;dialog.Controls.Add(body);dialog.ActiveControl=title;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            bool old=updatingDynamic;updatingDynamic=true;try{var draft=g.Rows.Cast<DataGridViewRow>().FirstOrDefault(IsDraft);if(draft!=null)g.Rows.Remove(draft);int index=g.Rows.Add(false,file,"0",title.Text.Trim());var row=g.Rows[index];row.Cells[4].ToolTipText="Rimuovi scheda dall’elenco";EnsureJobDraft(g);RenumberJobs(g);SelectJobRow(g,row);}finally{updatingDynamic=old;}FitColumns();MarkGrid("Schede");
        }
        void DeleteJob(DataGridViewRow row){
            if(!g.EndEdit()||row.DataGridView!=g||IsDraft(row))return;
            if(MessageBox.Show(this,"Rimuovere la scheda dall’elenco? Il file Word originale verrà conservato.","Rimuovi lavorazione",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            int index=row.Index;bool old=updatingDynamic;updatingDynamic=true;try{g.Rows.Remove(row);EnsureJobDraft(g);RenumberJobs(g);if(g.Rows.Count>1)SelectJobRow(g,g.Rows[Math.Min(index,g.Rows.Count-2)]);}finally{updatingDynamic=old;}FitColumns();MarkGrid("Schede");
        }
        AddButton(tools,"Seleziona tutti",()=>SelectAll(true),height:44);AddButton(tools,"Deseleziona tutti",()=>SelectAll(false),height:44);
        AddButton(tools,"↑ Su",()=>Move(-1),height:44);AddButton(tools,"↓ Giù",()=>Move(1),height:44);
        AddButton(tools,"Apri scheda",()=>{if(g.CurrentRow is { } row&&!IsDraft(row)){var file=layout.SheetPath(CellText(row,1));if(!File.Exists(file))throw new FileNotFoundException("Scheda non trovata.",file);Process.Start(new ProcessStartInfo(file){UseShellExecute=true});}},height:44);
        AddButton(tools,"+ Aggiungi",AddJob,true,height:44);
        g.CellDoubleClick+=(s,e)=>{if(e.RowIndex<0||e.RowIndex>=g.Rows.Count||IsDraft(g.Rows[e.RowIndex]))return;var row=g.Rows[e.RowIndex];if(e.ColumnIndex==3){g.CurrentCell=row.Cells[3];g.BeginEdit(true);return;}if(e.ColumnIndex!=1)return;try{string? file=PickJobFile();if(file==null)return;if(Duplicate(file,row)){Error("La scheda è già presente nell’elenco.");return;}row.Cells[1].Value=file;FitColumns();MarkGrid("Schede");}catch(Exception ex){Error(ex.Message);}};
        g.CellEndEdit+=(s,e)=>FitColumns();
        g.CellPainting+=(sender,e)=>{if(e.RowIndex>=0&&e.ColumnIndex==0&&IsDraft(g.Rows[e.RowIndex])){e.PaintBackground(e.CellBounds,true);e.Paint(e.CellBounds,DataGridViewPaintParts.Border);e.Handled=true;}};
        WireActionColumn(g,4,row=>{if(IsDraft(row))AddJob();else DeleteJob(row);});
        g.Parent!.BringToFront();FitColumns();
    }
    void BuildDynamicControls(Panel page,DataGridView g,string name){
        bool workers=name=="Dati_Lavoratori",roles=name=="Rubrica_MANSIONI";
        var header=page.Controls.OfType<Label>().First();if(workers)workerHelp=header;page.Controls.Remove(header);
        var toolsRow=new TableLayoutPanel{Dock=DockStyle.Top,Height=58,ColumnCount=2,RowCount=1,BackColor=Bg,Margin=Padding.Empty};toolsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));toolsRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));toolsRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));header.Dock=DockStyle.Fill;header.Margin=Padding.Empty;toolsRow.Controls.Add(header,0,0);
        var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,BackColor=Bg,Padding=new Padding(0,0,0,2),Margin=Padding.Empty};
        if(workers||name=="Dati_Chimici"){AddButton(toolbar,"Deseleziona tutti",()=>BulkSelect(name,false),height:44);AddButton(toolbar,"Seleziona tutti",()=>BulkSelect(name,true),height:44);if(workers){AddButton(toolbar,"Personale",()=>ShowPage("Rubrica_PERSONALE"),height:44);AddButton(toolbar,"Nuova mansione",()=>EditRole(),height:44);}}else if(name is "Rubrica_PERSONALE" or "Rubrica_SUB")AddButton(toolbar,name=="Rubrica_PERSONALE"?"Aggiungi lavoratore":"Aggiungi subappaltatore",()=>{CompactDynamic(name);var row=g.Rows.Cast<DataGridViewRow>().First(IsDraft);g.CurrentCell=row.Cells[0];g.BeginEdit(true);},height:44);
        if(roles){
            AddButton(toolbar,"Aggiungi mansione",()=>EditRole(),true,height:44);
            AddButton(toolbar,"Rinomina",()=>{if(g.CurrentRow is { } row&&!IsDraft(row)&&!ProtectedRole(CellText(row,0)))EditRole(CellText(row,0));},height:44);
        }
        if(IsRubric(name))foreach(RoundedButton b in toolbar.Controls){
            b.RubricStyle=true;b.BackColor=b.ForeColor==Color.White||(!roles&&b.Text.StartsWith("Aggiungi",StringComparison.Ordinal))?UiTheme.RubricAccent:UiTheme.RubricIdle;
            b.ForeColor=b.BackColor==UiTheme.RubricAccent?Color.White:UiTheme.RubricDark;b.Invalidate();
        }
        toolsRow.Controls.Add(toolbar,1,0);page.Controls.Add(toolsRow);toolsRow.SendToBack();
        var toolbarNames=toolbar.Controls.Cast<RoundedButton>().Select(b=>b.Text).ToArray();bool fittingTools=false;void FitTools(){if(fittingTools||toolsRow.ClientSize.Width<200)return;fittingTools=true;toolsRow.SuspendLayout();try{var buttons=toolbar.Controls.Cast<RoundedButton>().ToArray();int commandWidth=buttons.Select((b,i)=>TextRenderer.MeasureText(toolbarNames[i],b.Font).Width+48).Sum();bool narrow=commandWidth>toolsRow.ClientSize.Width-10;for(int i=0;i<buttons.Length;i++){var b=buttons[i];b.Text=narrow?toolbarNames[i] switch{"Seleziona tutti"=>"Tutti","Deseleziona tutti"=>"Nessuno","Aggiungi lavoratore"=>"Aggiungi","Aggiungi subappaltatore"=>"Aggiungi","Aggiungi mansione"=>"Aggiungi",_=>toolbarNames[i]}:toolbarNames[i];hints.SetToolTip(b,toolbarNames[i]);b.Width=Math.Min(Math.Max(1,toolsRow.ClientSize.Width/Math.Max(1,buttons.Length)-10),TextRenderer.MeasureText(b.Text,b.Font).Width+40);}commandWidth=buttons.Sum(b=>b.Width+b.Margin.Horizontal);int capWidth=TextRenderer.MeasureText(header.Text,header.Font).Width+12;bool wrap=commandWidth+capWidth>toolsRow.ClientSize.Width;toolsRow.RowCount=2;if(toolsRow.RowStyles.Count<2)toolsRow.RowStyles.Add(new RowStyle(SizeType.Absolute,0));toolsRow.SetColumnSpan(header,1);toolsRow.SetColumnSpan(toolbar,1);toolsRow.SetCellPosition(header,new TableLayoutPanelCellPosition(0,0));toolsRow.SetCellPosition(toolbar,new TableLayoutPanelCellPosition(wrap?0:1,wrap?1:0));if(wrap){toolsRow.SetColumnSpan(header,2);toolsRow.SetColumnSpan(toolbar,2);}int bh=Math.Max(46,Font.Height+20);int hh=Math.Max(36,TextRenderer.MeasureText(header.Text,header.Font,new Size(Math.Max(100,toolsRow.ClientSize.Width-12),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+12);toolsRow.RowStyles[0].SizeType=SizeType.Absolute;toolsRow.RowStyles[0].Height=wrap?hh:bh+10;toolsRow.RowStyles[1].SizeType=SizeType.Absolute;toolsRow.RowStyles[1].Height=wrap?bh+10:0;toolsRow.Height=(int)(toolsRow.RowStyles[0].Height+toolsRow.RowStyles[1].Height);foreach(var b in buttons)b.Height=bh;}finally{toolsRow.ResumeLayout(true);fittingTools=false;}}toolsRow.SizeChanged+=(s,e)=>FitTools();FitTools();
        if(name=="Dati_Chimici"){var searchBar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=Math.Max(48,Font.Height+22),WrapContents=false,Padding=new Padding(0,4,0,4),Margin=Padding.Empty};var filter=new TextBox{Width=280,PlaceholderText="Cerca sostanza o produttore…",Font=UiTheme.Font(12)};var only=new CheckBox{Text="Solo selezionati",AutoSize=true,Margin=new Padding(12,6,0,0),ForeColor=Navy};searchBar.Controls.Add(filter);searchBar.Controls.Add(only);page.Controls.Add(searchBar);searchBar.SendToBack();void Filter(){if(IsDisposed||g.IsDisposed||!g.EndEdit())return;g.CurrentCell=null;foreach(DataGridViewRow row in g.Rows){row.Visible=IsDraft(row)||((!only.Checked||Checked(row,3))&&Enumerable.Range(0,3).Any(i=>CellText(row,i).Contains(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)));}}refreshChemicalFilter=Filter;resetChemicalFilter=()=>{filter.Clear();only.Checked=false;Filter();};filter.TextChanged+=(s,e)=>Filter();only.CheckedChanged+=(s,e)=>Filter();g.CellValueChanged+=(s,e)=>{if(!loading&&!updatingDynamic&&only.Checked&&e.RowIndex>=0&&e.ColumnIndex==3)BeginInvoke(new Action(Filter));};g.RowsAdded+=(s,e)=>{if(!loading&&only.Checked)BeginInvoke(new Action(Filter));};}

        if(workers){
            var summary=new TableLayoutPanel{Dock=DockStyle.Bottom,Height=146,ColumnCount=4,RowCount=1,BackColor=Bg,Padding=new Padding(0,6,0,0),Margin=Padding.Empty};summary.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            string[] captions={"Direttore tecnico presente","Capocantiere presente","Lavoratori presenti","Addetti alle emergenze presenti"};
            var labels=new Label[4];var layouts=new TableLayoutPanel[4];var cards=new RoundedPanel[4];
            for(int i=0;i<4;i++){
                summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
                var card=new RoundedPanel{Dock=DockStyle.Fill,BackColor=Color.White,Radius=10,Margin=new Padding(3),Padding=new Padding(12,10,12,10)};
                var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,Padding=Padding.Empty};content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                content.RowStyles.Add(new RowStyle(SizeType.Absolute,42));content.RowStyles.Add(new RowStyle(SizeType.Absolute,60));card.Controls.Add(content);
                var caption=new Label{Text=captions[i],Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",10),Margin=Padding.Empty,UseMnemonic=false};
                content.Controls.Add(caption,0,0);
                var value=new Label{Dock=DockStyle.Fill,ForeColor=Teal,Font=new Font("Segoe UI",i<2?12:19,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=false,Margin=Padding.Empty,UseMnemonic=false};
                workerSummary[i]=value;content.Controls.Add(value,0,1);summary.Controls.Add(card,i,0);labels[i]=caption;layouts[i]=content;cards[i]=card;
            }
            var summaryCaptionFont=labels[0].Font;var summaryNameFont=workerSummary[0].Font;var summaryNumberFont=workerSummary[2].Font;
            var smallCaption=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel);var smallName=new Font("Segoe UI",17,FontStyle.Bold,GraphicsUnit.Pixel);var smallNumber=new Font("Segoe UI",25,FontStyle.Bold,GraphicsUnit.Pixel);
            bool fitting=false;
            void FitSummary(){
                if(fitting||summary.ClientSize.Width<200)return;fitting=true;try{
                    int labelHeight=compactLayout?23:38,valueHeight=compactLayout?32:54;
                    for(int i=0;i<4;i++){
                        labels[i].Font=compactLayout?smallCaption:summaryCaptionFont;workerSummary[i].Font=compactLayout?(i<2?smallName:smallNumber):(i<2?summaryNameFont:summaryNumberFont);
                        cards[i].Padding=compactLayout?new Padding(7,4,7,4):new Padding(12,10,12,10);
                    }
                    for(int i=0;i<4;i++){
                        int w=Math.Max(60,summary.ClientSize.Width/4-cards[i].Margin.Horizontal-cards[i].Padding.Horizontal-6);
                        var flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
                        labelHeight=Math.Max(labelHeight,Math.Max(labels[i].Font.Height,TextRenderer.MeasureText(labels[i].Text,labels[i].Font,new Size(w,0),flags).Height)+(compactLayout?4:12));
                        valueHeight=Math.Max(valueHeight,Math.Max(workerSummary[i].Font.Height,TextRenderer.MeasureText(workerSummary[i].Text,workerSummary[i].Font,new Size(w,0),flags).Height)+(compactLayout?6:16));
                    }
                    int h=Math.Max(compactLayout?82:146,labelHeight+valueHeight+summary.Padding.Vertical+cards[0].Margin.Vertical+cards[0].Padding.Vertical+6);
                    for(int i=0;i<4;i++){layouts[i].RowStyles[0].Height=labelHeight;layouts[i].RowStyles[1].Height=valueHeight;}
                    if(summary.Height!=h)summary.Height=h;
                }finally{fitting=false;}
            }
            fitWorkerSummary=FitSummary;summary.SizeChanged+=(s,e)=>FitSummary();page.Controls.Add(summary);summary.SendToBack();FitSummary();
        }else if(name=="Dati_Chimici"){chemicalSummary=new Label{Dock=DockStyle.Bottom,Height=38,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty};page.Controls.Add(chemicalSummary);chemicalSummary.SendToBack();}
        // Ordine Z esplicito: didascalia e toolbar Top, riepilogo Bottom, frame Fill per ultimo.
        var frame=g.Parent!;frame.BringToFront();
        if(workers||roles)return;
        WireActionColumn(g,DataColumns(name),row=>{if(IsDraft(row)){if(!HasName(row)){g.CurrentCell=row.Cells[0];g.BeginEdit(true);return;}CompactDynamic(name);}else DeleteDynamic(name,row);});
    }
    void WireActionColumn(DataGridView g,int actionIndex,Action<DataGridViewRow> action,Func<DataGridViewRow,bool>? locked=null){
        g.CellPainting+=(sender,e)=>{
            if(e.RowIndex<0||e.ColumnIndex!=actionIndex||e.Graphics is not Graphics gr)return;
            var row=g.Rows[e.RowIndex];e.PaintBackground(e.CellBounds,true);e.Paint(e.CellBounds,DataGridViewPaintParts.Border);var b=e.CellBounds;
            bool draft=IsDraft(row);int size=Math.Max(1,Math.Min(Math.Max(draft?30:28,(int)Math.Round((draft?30:28)*g.DeviceDpi/96f)),Math.Min(b.Width-10,b.Height-8)));
            var state=gr.Save();try{
                gr.SmoothingMode=SmoothingMode.AntiAlias;gr.TranslateTransform(b.X+(b.Width-size)/2f,b.Y+(b.Height-size)/2f);gr.ScaleTransform(size/24f,size/24f);
                bool rubric=IsRubric(g.Parent?.Parent?.Name??"");
                using var pen=new Pen(rubric?(draft?UiTheme.RubricAccent:UiTheme.RubricDark):(draft?Teal:Color.FromArgb(54,85,101)),2f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                if(draft){gr.DrawLine(pen,3,12,21,12);gr.DrawLine(pen,12,3,12,21);}
                else if(locked?.Invoke(row)==true){gr.DrawArc(pen,7,2,10,12,180,180);gr.DrawRectangle(pen,5,9,14,12);gr.DrawLine(pen,12,13,12,17);}
                else{gr.DrawLine(pen,2,5,22,5);gr.DrawLines(pen,new[]{new Point(8,5),new Point(8,2),new Point(16,2),new Point(16,5)});gr.DrawLines(pen,new[]{new Point(5,5),new Point(6,22),new Point(18,22),new Point(19,5)});gr.DrawLine(pen,10,9,10,18);gr.DrawLine(pen,14,9,14,18);}
            }finally{gr.Restore(state);}
            e.Paint(e.CellBounds,DataGridViewPaintParts.Focus);e.Handled=true;
        };
        g.CellContentClick+=(s,e)=>{if(e.RowIndex<0||e.ColumnIndex!=actionIndex||e.RowIndex>=g.Rows.Count)return;var row=g.Rows[e.RowIndex]; if(locked?.Invoke(row)==true)return; // non rimuovere durante l'evento interno della griglia
            BeginInvoke(new Action(()=>{try{if(row.DataGridView!=g||!g.EndEdit())return;action(row);}catch(Exception ex){Error(ex.Message);}}));};
    }
    void RefreshWorkerSummary(){if(!grids.TryGetValue("Dati_Lavoratori",out var g)||workerSummary[0]==null)return;
        var present=g.Rows.Cast<DataGridViewRow>().Where(r=>!IsDraft(r)&&HasName(r)&&Checked(r,2)).ToList();
        string Leader(string group){var list=present.Where(r=>WorkerGroup(CellText(r,1))==group).Select(r=>CellText(r,0)).ToArray();return list.Length==0?"Non selezionato":list.Length==1?list[0]:"Da verificare ("+list.Length+")";}
        workerSummary[0].Text=Leader("DT");workerSummary[1].Text=Leader("CC");workerSummary[2].Text=present.Count.ToString();workerSummary[3].Text=present.Count(r=>EmergencyRole(CellText(r,1))).ToString();fitWorkerSummary?.Invoke();
    }
    void UpdateDynamicRow(string name,DataGridViewRow row,int column){
        bool old=updatingDynamic;updatingDynamic=true;try{
            if(name=="Dati_Chimici"){bool selectable=!IsDraft(row)&&HasName(row);row.Cells[3].ReadOnly=!selectable;if(!selectable)row.Cells[3].Value=false;return;}
            if(name!="Dati_Lavoratori")return;
            if(column==3)row.Cells[1].Value=PersonnelRules.WithEmergency(CellText(row,1),Checked(row,3));
            else row.Cells[3].Value=EmergencyRole(CellText(row,1));
            string group=WorkerGroup(CellText(row,1));
            if(Checked(row,2)&&group.Length>0&&(column==1||column==2)){
                foreach(DataGridViewRow other in row.DataGridView!.Rows)if(other!=row&&Checked(other,2)&&WorkerGroup(CellText(other,1))==group)other.Cells[2].Value=false;
            }
            if(column>=0)SyncLeaders();
        }finally{updatingDynamic=old;}
    }
    void EnsureDraft(string name){var g=grids[name];if(g.Rows.Cast<DataGridViewRow>().Any(IsDraft))return;int i=g.Rows.Add();var row=g.Rows[i];row.Tag=DraftRow;row.Cells[DataColumns(name)].ToolTipText="Aggiungi alla lista";if(name=="Dati_Chimici")row.Cells[3].ReadOnly=true;g.InvalidateRow(i);}
    void CompactDynamic(string name){if(!DynamicGrid(name))return;var g=grids[name];if(!g.EndEdit())return;bool old=updatingDynamic;updatingDynamic=true;g.SuspendLayout();bool changed=false;
        try{for(int i=g.Rows.Count-1;i>=0;i--){var row=g.Rows[i];if(IsDraft(row)){if(!HasName(row))continue;row.Tag=name=="Rubrica_PERSONALE"?Guid.NewGuid().ToString("N"):null;row.Cells[DataColumns(name)].ToolTipText="Elimina dall'archivio";UpdateDynamicRow(name,row,-1);changed=true;}else if(!HasData(name,row)){g.Rows.RemoveAt(i);changed=true;}}EnsureDraft(name);}
        finally{g.ResumeLayout(true);updatingDynamic=old;}if(changed)MarkGrid(name);RefreshGridCounter(name);
    }
    void DeleteDynamic(string name,DataGridViewRow row){var g=grids[name];if(!g.EndEdit()||row.DataGridView!=g||IsDraft(row))return;
        if(name=="Rubrica_PERSONALE"&&grids["Dati_Lavoratori"].Rows.Cast<DataGridViewRow>().Any(w=>Equals(w.Tag,row.Tag)&&Checked(w,2))){Error("Deseleziona prima il lavoratore nel cantiere corrente.");return;}
        if(MessageBox.Show("Vuoi eliminare definitivamente "+(HasName(row)?CellText(row,0):"questa riga")+" dall'archivio? I POS già emessi restano invariati.","Elimina voce",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        bool old=updatingDynamic;updatingDynamic=true;try{g.Rows.Remove(row);EnsureDraft(name);}finally{updatingDynamic=old;}MarkGrid(name);
    }
    void BulkSelect(string name,bool value){var g=grids[name];if(!g.EndEdit())return;CompactDynamic(name);bool old=updatingDynamic;updatingDynamic=true;g.SuspendLayout();try{foreach(DataGridViewRow row in g.Rows){if(IsDraft(row)||!HasName(row))continue;if(name=="Dati_Lavoratori"){if(!value||WorkerGroup(CellText(row,1)).Length==0)row.Cells[2].Value=value;}else row.Cells[3].Value=value;}if(name=="Dati_Lavoratori")SyncLeaders();}finally{g.ResumeLayout(true);updatingDynamic=old;}if(name=="Dati_Lavoratori"&&workerHelp!=null)workerHelp.Text=value?"Selezionati i tecnici; DT e capocantiere invariati.":"Seleziona i lavoratori e almeno un addetto alle emergenze presenti in cantiere.";MarkGrid(name);if(name=="Dati_Chimici")refreshChemicalFilter?.Invoke();}
    List<string> WorkerIssues(){var result=new List<string>();var present=model.Workers.Where(w=>PosData.Yes(PosData.Cell(w,2))).ToList();foreach(var group in new[]{"DT","CC"})if(present.Count(w=>WorkerGroup(PosData.Cell(w,1))==group)>1)result.Add(group=="DT"?"Seleziona un solo direttore tecnico di cantiere nel tab Lavoratori.":"Seleziona un solo capocantiere nel tab Lavoratori (anche se addetto alle emergenze).");foreach(var w in present){if(!WorkerRoles.Contains(PosData.Cell(w,1),StringComparer.OrdinalIgnoreCase))result.Add("Verifica la mansione di "+PosData.Cell(w,0)+" nel tab Lavoratori.");if(!model.Personnel.Any(p=>PosData.Cell(p,3)==PosData.Cell(w,4)))result.Add("Anagrafica personale mancante: "+PosData.Cell(w,0));}return result;}
    sealed record PersonChoice(string Id,string Display){public override string ToString()=>Display;}
    void UpdateContact(string suffix){var id=((ComboBox)fields["NOME_"+suffix]).SelectedItem is PersonChoice choice?choice.Id:"";var r=model.Personnel.FirstOrDefault(x=>PosData.Cell(x,3)==id);fields["TEL_"+suffix].Text=r==null?"":PosData.Cell(r,1);fields["EMAIL_"+suffix].Text=r==null?"":PosData.Cell(r,2);}
    void SyncLeaders(){if(!grids.TryGetValue("Dati_Lavoratori",out var g))return;bool old=updatingDynamic;updatingDynamic=true;try{foreach(var key in new[]{"DT","CC"}){var matches=g.Rows.Cast<DataGridViewRow>().Where(w=>Checked(w,2)&&WorkerGroup(CellText(w,1))==key).ToList();var cb=(ComboBox)fields["NOME_"+key];string id=matches.Count==1?Convert.ToString(matches[0].Tag)??"":"";int index=Math.Max(0,cb.Items.Cast<PersonChoice>().ToList().FindIndex(x=>x.Id==id));if(cb.SelectedIndex!=index)cb.SelectedIndex=index;UpdateContact(key);}}finally{updatingDynamic=old;}}
    void AssignLeader(string group,string id){var g=grids["Dati_Lavoratori"];if(!g.EndEdit())return;bool old=updatingDynamic;updatingDynamic=true;try{
        var selected=g.Rows.Cast<DataGridViewRow>().FirstOrDefault(w=>id.Length>0&&Equals(w.Tag,id));
        foreach(DataGridViewRow w in g.Rows){if(w==selected)continue;if(WorkerGroup(CellText(w,1))==group&&Checked(w,2))w.Cells[2].Value=false;}
        if(selected!=null){selected.Cells[1].Value=PersonnelRules.Role(group,Checked(selected,3));selected.Cells[2].Value=true;}
        SyncLeaders();
    }finally{updatingDynamic=old;}MarkGrid("Dati_Lavoratori");}
}
