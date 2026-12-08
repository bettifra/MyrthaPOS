using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;


namespace MyrthaPOS;
internal sealed class DescriptionEditor : UserControl
{
    readonly Func<PosData> get; readonly Action changed; readonly Func<int> subCount; readonly Func<string[]> subNames; readonly Action<int> preview; readonly Action openSubs;
    readonly TableLayoutPanel tabs=new(){Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
    readonly Button[] sectionButtons=new Button[3];
    int section;
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,ShowCellToolTips=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,BackgroundColor=Color.White,BorderStyle=BorderStyle.None};
    readonly TableLayoutPanel commands=new(){Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,BackColor=UiTheme.Background};
    readonly FlowLayoutPanel insertCommands=CommandGroup(),editCommands=CommandGroup(),previewCommands=CommandGroup();
    static FlowLayoutPanel CommandGroup()=>new(){Dock=DockStyle.Fill,WrapContents=true,Margin=Padding.Empty,Padding=new Padding(2),BackColor=UiTheme.Background};
    readonly Panel activityPanel=new(){Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(8)};
    readonly Label declarationLabel=new(){Dock=DockStyle.Top,AutoSize=true,ForeColor=UiTheme.Navy};
    readonly TextBox activityEditor=new(){Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,WordWrap=true};
    readonly FlowLayoutPanel subPanel=new(){Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=new Padding(5),BackColor=UiTheme.Selection};
    readonly ComboBox mode=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=390};
    readonly Label subStatus=new(){AutoSize=true,MaximumSize=new Size(780,0),Margin=new Padding(8,8,8,4)};
    readonly Label info=new(){Dock=DockStyle.Bottom,Height=40,TextAlign=ContentAlignment.MiddleLeft,ForeColor=UiTheme.Navy};
    Button edit,up,down,delete,image,pair,multi;
    bool loading;
    Action? fitLayout;
    int Section=>section;
    List<DescriptionBlock> Blocks=>get().Description.Blocks(Section);
    int Selected=>grid.CurrentRow?.Index??-1;
    internal static Button Cmd(string text,Action action,bool primary=false){
        var b=new RoundedButton{Text=text,AutoSize=true,Height=42,MinimumSize=new Size(44,42),AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(9,3,9,3),BackColor=primary?UiTheme.Teal:Color.White,ForeColor=primary?Color.White:UiTheme.Navy,Margin=new Padding(3),AccessibleName=text};
        b.Click+=(sender,e)=>action();return b;
    }
    Button Add(FlowLayoutPanel group,string name,Action action,bool primary=false){var b=Cmd(name,action,primary);group.Controls.Add(b);return b;}
    static string TypeLabel(DescriptionBlock b)=>b.Kind switch{
        "text"=>"¶  Testo","heading"=>"T  Sottotitolo","image"=>"▧  Immagine · "+b.Width+" cm","pair"=>"▥  Due immagini · "+b.Ratio,"break"=>"↵  Interruzione pagina",_=>b.Kind};
    void FitTypeColumn(){
        if(grid.Columns.Count==0)return;
        var labels=new[]{"Tipo","¶  Testo","T  Sottotitolo","▧  Immagine · 8 cm","▧  Immagine · 12 cm","▧  Immagine · 16 cm","▥  Due immagini · 16:9","▥  Due immagini · 4:3","▥  Due immagini · 1:1","↵  Interruzione pagina"};
        int width=labels.Max(t=>TextRenderer.MeasureText(t,grid.Font).Width)+grid.DefaultCellStyle.Padding.Horizontal+(int)Math.Ceiling(24*grid.DeviceDpi/96f);
        int min=(int)Math.Ceiling(190*grid.DeviceDpi/96f);
        grid.Columns[0].MinimumWidth=Math.Max(min,width);grid.Columns[0].Width=grid.Columns[0].MinimumWidth;
    }
    public DescriptionEditor(Func<PosData> get,Action changed,Func<int> subCount,Func<string[]> subNames,Action<int> preview,Action openSubs){
        this.get=get;this.changed=changed;this.subCount=subCount;this.subNames=subNames;this.preview=preview;this.openSubs=openSubs;
        Dock=DockStyle.Fill;Font=UiTheme.Font(12);BackColor=UiTheme.Background;
        // Tre intestazioni senza numeri; dimensionamento omogeneo e testo su più righe.
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,29));tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        for(int i=0;i<3;i++){int index=i;var button=Cmd(DescriptionRules.Titles[i],()=>{section=index;RefreshData();});button.AutoSize=false;((RoundedButton)button).WrapText=true;button.Dock=DockStyle.Fill;button.Padding=new Padding(3);button.Font=UiTheme.Font(12,FontStyle.Bold);sectionButtons[i]=button;tabs.Controls.Add(button,i,0);}
        UiTheme.StyleGrid(grid);grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Tipo",AutoSizeMode=DataGridViewAutoSizeColumnMode.None,Width=220,SortMode=DataGridViewColumnSortMode.NotSortable});grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Contenuto",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=180,SortMode=DataGridViewColumnSortMode.NotSortable});
        FitTypeColumn();grid.HandleCreated+=(s,e)=>FitTypeColumn();grid.FontChanged+=(s,e)=>FitTypeColumn();grid.DpiChangedAfterParent+=(s,e)=>FitTypeColumn();
        grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)Edit();};grid.SelectionChanged+=(s,e)=>Selection();
        commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));commands.RowStyles.Add(new RowStyle(SizeType.Absolute,52));commands.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
        Add(insertCommands,"+ Testo",()=>AddBlock("text"),true);Add(insertCommands,"+ Sottotitolo",()=>AddBlock("heading"));image=Add(insertCommands,"+ Immagine",()=>AddBlock("image"));pair=Add(insertCommands,"+ Due immagini",()=>AddBlock("pair"));multi=Add(insertCommands,"+ Più file",Multi);Add(insertCommands,"+ Interruzione pagina",()=>AddBlock("break"));
        edit=Add(editCommands,"Modifica",Edit);up=Add(editCommands,"↑ Su",()=>MoveBlock(-1));down=Add(editCommands,"↓ Giù",()=>MoveBlock(1));delete=Add(editCommands,"Elimina",Delete);
        previewCommands.FlowDirection=FlowDirection.RightToLeft;Add(previewCommands,"Anteprima Word",()=>preview(Section));Add(previewCommands,"Anteprima rapida",ShowQuickPreview);
        var actionRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,300));actionRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));actionRow.Controls.Add(editCommands,0,0);actionRow.Controls.Add(previewCommands,1,0);
        commands.Controls.Add(insertCommands,0,0);commands.Controls.Add(actionRow,0,1);
        mode.Items.AddRange(new object[]{"Seleziona modalità…",DescriptionRules.Modes[0],DescriptionRules.Modes[1],DescriptionRules.Modes[2]});
        void FitMode(){int required=mode.Items.Cast<object>().Max(x=>TextRenderer.MeasureText(Convert.ToString(x)??"",mode.Font).Width)+SystemInformation.VerticalScrollBarWidth+24;int limit=Math.Max(120,Screen.FromControl(this).WorkingArea.Width-40);mode.DropDownWidth=Math.Min(required,limit);int available=Math.Max(120,subPanel.ClientSize.Width-subPanel.Padding.Horizontal-mode.Margin.Horizontal);int target=Math.Min(required,Math.Min(limit,available));if(mode.Width!=target)mode.Width=target;}
        mode.FontChanged+=(s,e)=>FitMode();mode.DpiChangedAfterParent+=(s,e)=>FitMode();subPanel.SizeChanged+=(s,e)=>FitMode();HandleCreated+=(s,e)=>FitMode();FitMode();mode.SelectedIndexChanged+=(s,e)=>{if(loading)return;get().Description.SubMode=mode.SelectedIndex switch{1=>"none",2=>"partial",3=>"total",_=>""};changed();UpdateInfo();UpdateSubView();};
        subPanel.Controls.Add(new Label{Text="Modalità di subappalto",AutoSize=true,Margin=new Padding(5,9,5,5)});subPanel.Controls.Add(mode);subPanel.Controls.Add(Cmd("Apri Subappaltatori",openSubs));subPanel.Controls.Add(Cmd("Anteprima rapida",ShowQuickPreview));subPanel.Controls.Add(Cmd("Anteprima Word",()=>preview(Section)));
        var content=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};content.Controls.Add(grid);grid.BringToFront();
        var activityLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4};activityLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));activityLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));activityLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));activityLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));activityLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        declarationLabel.Dock=DockStyle.Fill;activityLayout.Controls.Add(declarationLabel,0,0);activityLayout.Controls.Add(new Label{Text="Descrizione delle attività subappaltate *",AutoSize=true,Margin=new Padding(3,10,3,5)},0,1);activityLayout.Controls.Add(activityEditor,0,2);subStatus.Dock=DockStyle.Fill;activityLayout.Controls.Add(subStatus,0,3);activityPanel.Controls.Add(activityLayout);content.Controls.Add(activityPanel);
        activityEditor.TextChanged+=(s,e)=>{if(loading||Section!=2)return;var text=activityEditor.Text;get().Description.Subcontract=string.IsNullOrWhiteSpace(text)?new():new(){new(){Kind="text",Text=text}};changed();};
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty,Padding=Padding.Empty};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,62));shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,104));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        subPanel.Dock=DockStyle.Fill;commands.Dock=DockStyle.Fill;info.Dock=DockStyle.Fill;tabs.Dock=DockStyle.Fill;shell.Controls.Add(tabs,0,0);shell.Controls.Add(subPanel,0,1);shell.Controls.Add(commands,0,2);shell.Controls.Add(content,0,3);shell.Controls.Add(info,0,4);Controls.Add(shell);
        // Measure the command rows at their actual available width. No overlap when buttons wrap.
        bool fitting=false;
        int GroupWidth(FlowLayoutPanel group)=>group.Padding.Horizontal+group.Controls.Cast<Control>().Sum(c=>Math.Max(c.MinimumSize.Width,c.GetPreferredSize(Size.Empty).Width)+c.Margin.Horizontal);
        int GroupHeight(FlowLayoutPanel group,int width){
            int available=Math.Max(1,width-group.Padding.Horizontal),used=0,lineHeight=0,total=group.Padding.Vertical;
            foreach(Control c in group.Controls){var preferred=c.GetPreferredSize(Size.Empty);int w=Math.Max(c.MinimumSize.Width,preferred.Width)+c.Margin.Horizontal,h=Math.Max(c.MinimumSize.Height,preferred.Height)+c.Margin.Vertical;
                if(used>0&&used+w>available){total+=lineHeight;used=0;lineHeight=0;}used+=w;lineHeight=Math.Max(lineHeight,h);
            }return total+lineHeight+4;
        }
        void FitLayout(){
            if(fitting||shell.ClientSize.Width<200)return;fitting=true;try{
                int width=shell.ClientSize.Width;int height=62;
                for(int i=0;i<sectionButtons.Length;i++){var button=sectionButtons[i];int w=Math.Max(1,(int)(width*tabs.ColumnStyles[i].Width/100)-button.Margin.Horizontal-button.Padding.Horizontal-12);int measured=TextRenderer.MeasureText(button.Text,button.Font,new Size(w,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;height=Math.Max(height,measured+button.Margin.Vertical+16);}
                int previewWidth=GroupWidth(previewCommands)+8;
                if(GroupWidth(editCommands)+previewWidth>width)previewWidth=(int)(width*.45);
                previewWidth=Math.Clamp(previewWidth,1,width-1);
                int first=GroupHeight(insertCommands,width),second=Math.Max(GroupHeight(editCommands,width-previewWidth),GroupHeight(previewCommands,previewWidth));
                if(shell.RowStyles[0].Height!=height)shell.RowStyles[0].Height=height;
                if(actionRow.ColumnStyles[1].Width!=previewWidth)actionRow.ColumnStyles[1].Width=previewWidth;
                if(commands.RowStyles[0].Height!=first)commands.RowStyles[0].Height=first;
                if(commands.RowStyles[1].Height!=second)commands.RowStyles[1].Height=second;
                int toolbarHeight=Section==2?0:first+second;if(shell.RowStyles[2].Height!=toolbarHeight)shell.RowStyles[2].Height=toolbarHeight;
            }finally{fitting=false;}
        }
        shell.SizeChanged+=(s,e)=>FitLayout();HandleCreated+=(s,e)=>FitLayout();VisibleChanged+=(s,e)=>FitLayout();commands.VisibleChanged+=(s,e)=>FitLayout();FontChanged+=(s,e)=>FitLayout();DpiChangedAfterParent+=(s,e)=>FitLayout();
        // RefreshData can change section while the parent is hidden; update the row explicitly too.
        fitLayout=FitLayout;
        RefreshData();
    }
    void ShowQuickPreview(){try{QuickDescriptionPreview.Show(this,get(),Section,subNames());}catch(Exception ex){MessageBox.Show(this,ex.Message,"Anteprima rapida",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    public void GoTo(string key){int index=Array.IndexOf(DescriptionRules.Keys,key);if(index>=0)section=index;RefreshData();}
    public void RefreshData(int select=-1){loading=true;try{grid.Rows.Clear();for(int i=0;i<3;i++){sectionButtons[i].BackColor=i==Section?UiTheme.Teal:Color.White;sectionButtons[i].ForeColor=i==Section?Color.White:UiTheme.Navy;}if(Section!=2)foreach(var b in Blocks){string summary=b.Summary;string visible=(b.Kind is "text" or "heading")&&summary.Length>280?summary[..280]+"…":summary;int row=grid.Rows.Add(TypeLabel(b),visible);grid.Rows[row].Cells[1].ToolTipText=WrapTooltip(b.Kind is "text" or "heading"?b.Text:summary);}if(grid.Rows.Count>0)grid.CurrentCell=grid.Rows[Math.Clamp(select,0,grid.Rows.Count-1)].Cells[0];mode.SelectedIndex=get().Description.SubMode switch{"none"=>1,"partial"=>2,"total"=>3,_=>0};subPanel.Visible=Section==2;commands.Visible=Section!=2;image.Visible=pair.Visible=multi.Visible=Section!=2;
        if(Section==2){var old=Blocks.Where(b=>b.Kind is "text" or "heading").ToList();activityEditor.Text=string.Join("\n\n",old.Select(b=>b.Text));}UpdateSubView();}finally{loading=false;}fitLayout?.Invoke();Selection();UpdateInfo();}
    // A native tooltip otherwise tries to display an entire paragraph on a single line.
    string WrapTooltip(string text){
        var area=Screen.FromControl(grid).WorkingArea;int width=Math.Max(120,Math.Min(area.Width*2/3,(int)(850*grid.DeviceDpi/96f)));
        int maxLines=Math.Max(4,(area.Height/2)/Math.Max(1,grid.Font.Height));
        var lines=new List<string>();
        foreach(string paragraph in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                string candidate=line.Length==0?word:line+" "+word;
                if(line.Length>0&&TextRenderer.MeasureText(candidate,grid.Font).Width>width){lines.Add(line);line="";}
                string rest=word;
                if(line.Length==0){while(rest.Length>1&&TextRenderer.MeasureText(rest,grid.Font).Width>width){int n=1;while(n<rest.Length&&TextRenderer.MeasureText(rest[..(n+1)],grid.Font).Width<=width)n++;lines.Add(rest[..n]);rest=rest[n..];}line=rest;}
                else line=candidate;
                if(lines.Count>=maxLines)return string.Join("\n",lines.Take(maxLines))+"\n… Doppio clic per leggere tutto il testo.";
            }
            lines.Add(line);
            if(lines.Count>=maxLines)return string.Join("\n",lines.Take(maxLines))+"\n… Doppio clic per leggere tutto il testo.";
        }
        return string.Join("\n",lines);
    }
    void UpdateSubView(){bool sub=Section==2;activityPanel.Visible=sub;grid.Visible=!sub;if(sub){activityPanel.BringToFront();string m=get().Description.SubMode;declarationLabel.Text=DescriptionRules.Declaration(m);activityEditor.Enabled=m is "partial" or "total";activityEditor.Visible=activityEditor.Enabled;activityEditor.Parent!.Controls[1].Visible=activityEditor.Enabled;}}
    void UpdateInfo(){int images=Blocks.Sum(b=>b.Images.Count);info.Text=Section==2?"Le imprese provengono dalla scheda Subappaltatori; il testo descrive solo le attività affidate.":$"{Blocks.Count} blocchi · {images} immagini   |   Doppio clic per modificare; i nuovi blocchi seguono la riga selezionata.";string[] names=subNames();subStatus.Text=$"{subCount()} imprese dichiarate"+(names.Length>0?": "+string.Join(", ",names):"");bool conflict=(get().Description.SubMode=="none"&&subCount()>0)||((get().Description.SubMode is "partial" or "total")&&subCount()==0);subStatus.ForeColor=conflict?Color.Firebrick:UiTheme.Navy;subStatus.Visible=Section==2&&(get().Description.SubMode!="none"||conflict);if(conflict)subStatus.Text+=" · Verifica la coerenza con la dichiarazione.";}
    void Selection(){if(loading||edit==null)return;int n=Selected;bool valid=Section!=2&&n>=0&&n<Blocks.Count;edit.Enabled=valid&&Blocks[n].Kind!="break";delete.Enabled=valid;up.Enabled=valid&&n>0;down.Enabled=valid&&n<Blocks.Count-1;}
    // Shared by DescriptionWord when building proportional image frames.
    internal static void DrawFit(Graphics g,Image image,Rectangle rect){var fit=DescriptionRules.Fit(image.Width,image.Height,rect.Width,rect.Height);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(image,new RectangleF(rect.X+(rect.Width-(float)fit.Width)/2,rect.Y+(rect.Height-(float)fit.Height)/2,(float)fit.Width,(float)fit.Height));}
    void Insert(IEnumerable<DescriptionBlock> blocks){int at=Selected<0?Blocks.Count:Selected+1;var values=blocks.ToList();Blocks.InsertRange(at,values);changed();RefreshData(at+values.Count-1);}
    void AddBlock(string kind){var b=new DescriptionBlock{Kind=kind,Width=Section==0?16:12};if(kind=="break"||EditDialog(b))Insert(new[]{b});}
    void Edit(){int i=Selected;if(i<0||i>=Blocks.Count||Blocks[i].Kind=="break")return;var b=Blocks[i].Copy(false);if(EditDialog(b)){Blocks[i]=b;changed();RefreshData(i);}}
    void MoveBlock(int direction){int i=Selected,j=i+direction;if(i<0||j<0||j>=Blocks.Count)return;(Blocks[i],Blocks[j])=(Blocks[j],Blocks[i]);changed();RefreshData(j);}
    void Delete(){int i=Selected;if(i<0||i>=Blocks.Count)return;if(MessageBox.Show(this,"Rimuovere il blocco dalla bozza? I file originali e i POS archiviati rimarranno invariati.","Rimuovi blocco",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;Blocks.RemoveAt(i);changed();RefreshData(i);}
    void Multi(){using var f=new OpenFileDialog{Multiselect=true,Filter="Immagini (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"};if(f.ShowDialog(this)!=DialogResult.OK)return;try{var b=f.FileNames.Select(p=>new DescriptionBlock{Kind="image",Width=Section==0?16:12,Images=new(){DescriptionImage.FromFile(p)}}).ToList();Insert(b);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Immagini",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    bool EditDialog(DescriptionBlock b){try{using var d=new BlockDialog(b,DeviceDpi);return d.ShowDialog(this)==DialogResult.OK;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Editor",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}}
}
internal sealed class BlockDialog:Form
{
    static readonly Dictionary<string,Size> WindowSizes=new();
    readonly DescriptionBlock block;
    readonly Button ok;
    readonly RichEditor? rich;
    readonly TextBox? heading;
    readonly ComboBox? size;
    readonly ImageSlot[] slots=Array.Empty<ImageSlot>();
    public BlockDialog(DescriptionBlock b,int dpi){
        block=b;Text=b.Kind switch{"text"=>"Modifica testo","heading"=>"Sottotitolo","pair"=>"Immagini affiancate",_=>"Immagine"};
        AutoScaleMode=AutoScaleMode.None;Font=UiTheme.Font(12);BackColor=UiTheme.Background;StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;ShowInTaskbar=false;
        int S(int n)=>(int)Math.Ceiling(n*Math.Max(1f,dpi/96f));var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        Size=new Size(Math.Min(S(b.Kind=="pair"?1160:940),area.Width-24),Math.Min(S(730),area.Height-24));MinimumSize=new Size(Math.Min(S(620),area.Width-24),Math.Min(S(450),area.Height-24));
        if(WindowSizes.TryGetValue(b.Kind,out var previous))Size=new Size(Math.Clamp(previous.Width,MinimumSize.Width,Math.Max(MinimumSize.Width,area.Width-24)),Math.Clamp(previous.Height,MinimumSize.Height,Math.Max(MinimumSize.Height,area.Height-24)));
        FormClosed+=(x,y)=>WindowSizes[b.Kind]=WindowState==FormWindowState.Normal?Size:RestoreBounds.Size;
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(S(10))};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,S(66)));Controls.Add(shell);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(S(3))};ok=DescriptionEditor.Cmd("Conferma",Accept,true);ok.MinimumSize=new Size(S(100),S(42));footer.Controls.Add(ok);var cancel=DescriptionEditor.Cmd("Annulla",()=>{DialogResult=DialogResult.Cancel;Close();});cancel.MinimumSize=new Size(S(92),S(42));footer.Controls.Add(cancel);CancelButton=cancel;shell.Controls.Add(footer,0,1);
        if(b.Kind=="heading"){heading=new TextBox{Dock=DockStyle.Top,Text=b.Text,Font=UiTheme.Font(14,FontStyle.Bold)};var h=new Panel{Dock=DockStyle.Fill,Padding=new Padding(S(8))};h.Controls.Add(heading);shell.Controls.Add(h,0,0);Shown+=(x,y)=>heading.Focus();return;}
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.AutoSize));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.Controls.Add(body,0,0);
        if(b.Kind=="text"){
            rich=new RichEditor{Dock=DockStyle.Fill,Font=UiTheme.Font(12),AcceptsTab=false,DetectUrls=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.White,ScrollBars=RichTextBoxScrollBars.Vertical,Multiline=true,WordWrap=true};if(b.Rtf.Length>0)rich.Rtf=b.Rtf;else rich.Text=b.Text;
            var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Margin=Padding.Empty};var tips=new ToolTip();Disposed+=(x,y)=>tips.Dispose();void Tool(string name,string help,Action a){var button=DescriptionEditor.Cmd(name,()=>{a();rich.Focus();});button.MinimumSize=new Size(S(42),S(40));tools.Controls.Add(button);tips.SetToolTip(button,help);}
            Tool("↶","Annulla",()=>rich.Undo());Tool("↷","Ripristina",()=>rich.Redo());Tool("B","Grassetto",()=>rich.Toggle(FontStyle.Bold));Tool("I","Corsivo",()=>rich.Toggle(FontStyle.Italic));Tool("U","Sottolineato",()=>rich.Toggle(FontStyle.Underline));Tool("• Elenco","Elenco puntato",rich.Bullets);Tool("1. Elenco","Elenco numerato",rich.Numbering);Tool("Normale","Rimuovi elenco e formattazione",()=>{rich.ClearNumbering();rich.SelectionFont=rich.Font;});
            body.Controls.Add(tools,0,0);body.Controls.Add(rich,0,1);body.Controls.Add(new Label{AutoSize=true,Dock=DockStyle.Fill,Text="Testo giustificato in Word · CTRL+V per incollare",ForeColor=UiTheme.Navy,Margin=new Padding(3,S(4),3,S(4))},0,2);
            Shown+=(x,y)=>{rich.Focus();rich.SelectAll();rich.Justify();rich.Select(0,0);rich.ScrollToCaret();};return;
        }
        bool pair=b.Kind=="pair";var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true};bar.Controls.Add(new Label{Text=pair?"Formato comune (7,5 cm per riquadro)":"Larghezza nel Word",AutoSize=true,Margin=new Padding(4,S(8),8,4)});size=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=S(120)};size.Items.AddRange(pair?new object[]{"16:9","4:3","1:1"}:new object[]{"8 cm","12 cm","16 cm"});size.SelectedItem=pair?b.Ratio:b.Width+" cm";if(size.SelectedIndex<0)size.SelectedIndex=1;bar.Controls.Add(size);
        var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=pair?2:1,RowCount=1,Margin=Padding.Empty};table.RowStyles.Add(new RowStyle(SizeType.Percent,100));slots=new ImageSlot[pair?2:1];for(int i=0;i<slots.Length;i++){table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/slots.Length));slots[i]=new ImageSlot(i<b.Images.Count?b.Images[i]:null,pair?(i==0?"Immagine sinistra":"Immagine destra"):"Immagine",dpi);table.Controls.Add(slots[i],i,0);}
        if(pair)bar.Controls.Add(DescriptionEditor.Cmd("Scambia",()=>{var a=slots[0].Value();var c=slots[1].Value();slots[0].Set(c);slots[1].Set(a);}));body.Controls.Add(bar,0,0);body.Controls.Add(table,0,1);
    }
    void Accept(){try{if(heading!=null){if(string.IsNullOrWhiteSpace(heading.Text))throw new InvalidDataException("Inserisci il sottotitolo.");block.Text=heading.Text.Trim();}else if(rich!=null){if(string.IsNullOrWhiteSpace(rich.Text))throw new InvalidDataException("Inserisci il testo.");block.Text=rich.Text;block.Rtf=rich.Rtf??string.Empty;}else{var values=slots.Select(x=>x.Value()).ToList();if(values.Any(x=>x==null))throw new InvalidDataException("Carica tutte le immagini.");block.Images=values.Select(x=>x!).ToList();if(block.Kind=="pair")block.Ratio=size!.Text;else block.Width=int.Parse(size!.Text.Split(' ')[0]);}DialogResult=DialogResult.OK;Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Verifica contenuto",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}
internal sealed class ImageSlot:UserControl
{
    DescriptionImage? image;readonly PictureBox picture=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};readonly TextBox caption=new(){Dock=DockStyle.Bottom,Multiline=true,Height=70,ScrollBars=ScrollBars.Vertical};readonly Label name=new(){Dock=DockStyle.Top,Height=34,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    public ImageSlot(DescriptionImage? initial,string title,int dpi){
        int S(int n)=>(int)Math.Ceiling(n*Math.Max(1f,dpi/96f));Dock=DockStyle.Fill;Padding=new Padding(S(5));BackColor=UiTheme.Alternate;
        var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Margin=Padding.Empty};tools.Controls.Add(DescriptionEditor.Cmd("Sfoglia…",Browse));tools.Controls.Add(DescriptionEditor.Cmd("Incolla",Paste));
        var label=new Label{Text="Didascalia (facoltativa)",AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(3,S(5),3,3)};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Margin=Padding.Empty};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(32)));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(76)));
        name.Dock=DockStyle.Fill;caption.Dock=DockStyle.Fill;layout.Controls.Add(new Label{Text=title,AutoSize=true,ForeColor=UiTheme.Navy,Dock=DockStyle.Fill},0,0);layout.Controls.Add(tools,0,1);layout.Controls.Add(name,0,2);layout.Controls.Add(picture,0,3);layout.Controls.Add(label,0,4);layout.Controls.Add(caption,0,5);Controls.Add(layout);SetStyle(ControlStyles.Selectable,true);TabStop=true;Set(initial);picture.AllowDrop=true;picture.DragEnter+=(s,e)=>{if(e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};picture.DragDrop+=(s,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)LoadFile(files[0]);};picture.Click+=(s,e)=>Focus();
    }
    public DescriptionImage? Value()=>image==null?null:new DescriptionImage{Name=image.Name,Bytes=image.Bytes,Caption=caption.Text.Trim()};
    public void Set(DescriptionImage? value){image=value;var old=picture.Image;picture.Image=null;old?.Dispose();if(value!=null)picture.Image=value.Thumbnail(1000,800);caption.Text=value?.Caption??"";name.Text=value?.Name??"Trascina un’immagine qui";}
    void Browse(){using var f=new OpenFileDialog{Filter="Immagini (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"};if(f.ShowDialog(this)==DialogResult.OK)LoadFile(f.FileName);}
    void LoadFile(string path){try{var next=DescriptionImage.FromFile(path);next.Caption=caption.Text;Set(next);}catch(Exception e){MessageBox.Show(this,e.Message,"Immagine",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    void Paste(){try{using var clip=Clipboard.GetImage();if(clip==null)throw new InvalidDataException("Negli appunti non è presente un’immagine.");var next=DescriptionImage.FromImage(clip,"Immagine_appunti.png");next.Caption=caption.Text;Set(next);}catch(Exception e){MessageBox.Show(this,e.Message,"Immagine",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Control|Keys.V)&&!caption.Focused&&Clipboard.ContainsImage()){Paste();return true;}return base.ProcessCmdKey(ref msg,keyData);}
    protected override void Dispose(bool disposing){if(disposing){var img=picture.Image;picture.Image=null;img?.Dispose();}base.Dispose(disposing);}
}
internal sealed class RichEditor:RichTextBox
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct CharFormat {public uint cbSize,dwMask,dwEffects;public int yHeight,yOffset,crTextColor;public byte bCharSet,bPitchAndFamily;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string szFaceName;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,ref CharFormat lp);
    public void Toggle(FontStyle style){uint mask=style switch{FontStyle.Bold=>1u,FontStyle.Italic=>2u,FontStyle.Underline=>4u,_=>0u};if(mask==0)return;var f=new CharFormat{cbSize=(uint)Marshal.SizeOf<CharFormat>(),szFaceName=""};SendMessage(Handle,0x43A,new IntPtr(1),ref f);bool enabled=(f.dwMask&mask)!=0&&(f.dwEffects&mask)!=0;f.dwMask=mask;f.dwEffects=enabled?0u:mask;SendMessage(Handle,0x444,new IntPtr(1),ref f);}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Control|Keys.V)){if(!ReadOnly&&Clipboard.ContainsText())SelectedText=Clipboard.GetText();return true;}return base.ProcessCmdKey(ref msg,keyData);}
    protected override void WndProc(ref Message m){if(m.Msg==0x302){if(!ReadOnly&&Clipboard.ContainsText())SelectedText=Clipboard.GetText();return;}base.WndProc(ref m);}
    [StructLayout(LayoutKind.Sequential)] struct ParaFormat2{public uint cbSize,dwMask;public ushort wNumbering,wEffects;public int dxStartIndent,dxRightIndent,dxOffset;public ushort wAlignment;public short cTabCount;[MarshalAs(UnmanagedType.ByValArray,SizeConst=32)]public int[] rgxTabs;public int dySpaceBefore,dySpaceAfter,dyLineSpacing;public short sStyle;public byte bLineSpacingRule,bOutlineLevel;public ushort wShadingWeight,wShadingStyle,wNumberingStart,wNumberingStyle,wNumberingTab,wBorderSpace,wBorderWidth,wBorders;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,ref ParaFormat2 lp);
    public void Justify(){var p=new ParaFormat2{cbSize=(uint)Marshal.SizeOf<ParaFormat2>(),dwMask=8,wAlignment=4,rgxTabs=new int[32]};SendMessage(Handle,0x447,IntPtr.Zero,ref p);}
    // PFM_NUMBERINGSTYLE=0x2000, PFM_NUMBERINGTAB=0x4000, PFM_NUMBERINGSTART=0x8000.
    public void Bullets()=>SetNumbering(SelectionBullet?(ushort)0:(ushort)1);public void Numbering()=>SetNumbering(2);public void ClearNumbering()=>SetNumbering(0);
    void SetNumbering(ushort value){var p=new ParaFormat2{cbSize=(uint)Marshal.SizeOf<ParaFormat2>(),dwMask=0x20|0x1|0x4|0x2000|0x4000|0x8000,wNumbering=value,dxStartIndent=value==0?0:283,dxOffset=value==0?0:284,wNumberingStart=1,wNumberingStyle=0x200,wNumberingTab=284,rgxTabs=new int[32]};SendMessage(Handle,0x447,IntPtr.Zero,ref p);}
}
