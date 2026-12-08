using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MyrthaPOS;
internal sealed class DescriptionEditor : UserControl
{
    readonly Func<PosData> get; readonly Action changed; readonly Func<int> subCount; readonly Func<string[]> subNames; readonly Action<int> preview; readonly Action openSubs;
    readonly TableLayoutPanel tabs=new(){Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
    readonly Button[] sectionButtons=new Button[3];
    int section;
    readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,BackgroundColor=Color.White,BorderStyle=BorderStyle.None};
    readonly FlowLayoutPanel commands=new(){Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=new Padding(2),BackColor=UiTheme.Background};
    readonly FlowLayoutPanel subPanel=new(){Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=new Padding(5),BackColor=UiTheme.Selection};
    readonly ComboBox mode=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=390};
    readonly Label subStatus=new(){AutoSize=true,MaximumSize=new Size(780,0),Margin=new Padding(8,8,8,4)};
    readonly Label info=new(){Dock=DockStyle.Bottom,Height=40,TextAlign=ContentAlignment.MiddleLeft,ForeColor=UiTheme.Navy};
    readonly PictureBox thumbnail=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};
    readonly Label detail=new(){Dock=DockStyle.Bottom,Height=54,TextAlign=ContentAlignment.MiddleCenter,ForeColor=UiTheme.Navy};
    readonly Panel detailPanel=new(){Dock=DockStyle.Right,Width=250,Padding=new Padding(10),BackColor=UiTheme.Alternate};
    Button edit,up,down,delete,image,pair,multi;
    bool loading;
    int Section=>section;
    List<DescriptionBlock> Blocks=>get().Description.Blocks(Section);
    int Selected=>grid.CurrentRow?.Index??-1;
    internal static Button Cmd(string text,Action action,bool primary=false){var b=new Button{Text=text,AutoSize=true,Height=42,MinimumSize=new Size(44,42),AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(8,0,8,0),FlatStyle=FlatStyle.Flat,BackColor=primary?UiTheme.Teal:Color.White,ForeColor=primary?Color.White:UiTheme.Navy,Margin=new Padding(3),UseVisualStyleBackColor=false};b.FlatAppearance.BorderColor=Color.FromArgb(181,197,206);b.Click+=(s,e)=>action();return b;}
    Button Add(string name,Action action,bool primary=false){var b=Cmd(name,action,primary);commands.Controls.Add(b);return b;}
    public DescriptionEditor(Func<PosData> get,Action changed,Func<int> subCount,Func<string[]> subNames,Action<int> preview,Action openSubs){
        this.get=get;this.changed=changed;this.subCount=subCount;this.subNames=subNames;this.preview=preview;this.openSubs=openSubs;
        Dock=DockStyle.Fill;Font=UiTheme.Font(12);BackColor=UiTheme.Background;
        // Tre intestazioni senza numeri; dimensionamento omogeneo e testo su più righe.
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,29));tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        for(int i=0;i<3;i++){int index=i;var button=Cmd(DescriptionRules.Titles[i],()=>{section=index;RefreshData();});button.AutoSize=false;button.Dock=DockStyle.Fill;button.Padding=new Padding(3);button.Font=UiTheme.Font(12,FontStyle.Bold);sectionButtons[i]=button;tabs.Controls.Add(button,i,0);}
        UiTheme.StyleGrid(grid);grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Tipo",Width=140,SortMode=DataGridViewColumnSortMode.NotSortable});grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Contenuto",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=180,SortMode=DataGridViewColumnSortMode.NotSortable});
        grid.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)Edit();};grid.SelectionChanged+=(s,e)=>Selection();
        Add("+ Testo",()=>AddBlock("text"),true);Add("+ Sottotitolo",()=>AddBlock("heading"));image=Add("+ Immagine",()=>AddBlock("image"));pair=Add("+ Due immagini",()=>AddBlock("pair"));multi=Add("+ Più file",Multi);Add("+ Interruzione pagina",()=>AddBlock("break"));edit=Add("Modifica",Edit);up=Add("↑ Su",()=>MoveBlock(-1));down=Add("↓ Giù",()=>MoveBlock(1));delete=Add("Elimina",Delete);Add("Anteprima Word",()=>preview(Section));
        mode.Items.AddRange(new object[]{"Seleziona modalità…",DescriptionRules.Modes[0],DescriptionRules.Modes[1],DescriptionRules.Modes[2]});mode.SelectedIndexChanged+=(s,e)=>{if(loading)return;get().Description.SubMode=mode.SelectedIndex switch{1=>"none",2=>"partial",3=>"total",_=>""};changed();UpdateInfo();};
        subPanel.Controls.Add(new Label{Text="Modalità di subappalto",AutoSize=true,Margin=new Padding(5,9,5,5)});subPanel.Controls.Add(mode);subPanel.Controls.Add(Cmd("Apri Subappaltatori",openSubs));subPanel.Controls.Add(subStatus);
        detailPanel.Controls.Add(thumbnail);detailPanel.Controls.Add(detail);detail.BringToFront();
        var content=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};content.Controls.Add(grid);content.Controls.Add(detailPanel);grid.BringToFront();
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty,Padding=Padding.Empty};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,62));shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        subPanel.Dock=DockStyle.Fill;commands.Dock=DockStyle.Fill;info.Dock=DockStyle.Fill;tabs.Dock=DockStyle.Fill;shell.Controls.Add(tabs,0,0);shell.Controls.Add(subPanel,0,1);shell.Controls.Add(commands,0,2);shell.Controls.Add(content,0,3);shell.Controls.Add(info,0,4);Controls.Add(shell);
        Resize+=(s,e)=>detailPanel.Visible=ClientSize.Width>=850;detailPanel.Visible=ClientSize.Width>=850;
        RefreshData();
    }
    public void GoTo(string key){int index=Array.IndexOf(DescriptionRules.Keys,key);if(index>=0)section=index;RefreshData();}
    public void RefreshData(int select=-1){loading=true;try{grid.Rows.Clear();for(int i=0;i<3;i++){sectionButtons[i].BackColor=i==Section?UiTheme.Teal:Color.White;sectionButtons[i].ForeColor=i==Section?Color.White:UiTheme.Navy;}foreach(var b in Blocks)grid.Rows.Add(b.Kind switch{"text"=>"Testo","heading"=>"Sottotitolo","image"=>"Immagine · "+b.Width+" cm","pair"=>"Due immagini · "+b.Ratio,"break"=>"Interruzione",_=>b.Kind},b.Summary.Length>220?b.Summary[..220]+"…":b.Summary);if(grid.Rows.Count>0)grid.CurrentCell=grid.Rows[Math.Clamp(select,0,grid.Rows.Count-1)].Cells[0];mode.SelectedIndex=get().Description.SubMode switch{"none"=>1,"partial"=>2,"total"=>3,_=>0};subPanel.Visible=Section==2;image.Visible=pair.Visible=multi.Visible=Section!=2;}finally{loading=false;}Selection();UpdateInfo();}
    void UpdateInfo(){int images=Blocks.Sum(b=>b.Images.Count);info.Text=$"{Blocks.Count} blocchi · {images} immagini   |   Doppio clic per modificare; i nuovi blocchi seguono la riga selezionata.";string[] names=subNames();subStatus.Text=$"{subCount()} imprese dichiarate"+(names.Length>0?": "+string.Join(", ",names):"");bool conflict=(get().Description.SubMode=="none"&&subCount()>0)||((get().Description.SubMode is "partial" or "total")&&subCount()==0);subStatus.ForeColor=conflict?Color.Firebrick:UiTheme.Navy;}
    void Selection(){if(loading||edit==null)return;int n=Selected;bool valid=n>=0&&n<Blocks.Count;edit.Enabled=valid&&Blocks[n].Kind!="break";delete.Enabled=valid;up.Enabled=valid&&n>0;down.Enabled=valid&&n<Blocks.Count-1;var previous=thumbnail.Image;thumbnail.Image=null;previous?.Dispose();detail.Text="Seleziona un blocco";if(!valid)return;var b=Blocks[n];detail.Text=b.Kind is "image" or "pair"?string.Join("\n",b.Images.Select(x=>x.Caption.Length==0?x.Name:x.Caption)):b.Summary;if(b.Images.Count>0)try{if(b.Images.Count==1)thumbnail.Image=b.Images[0].Open();else{using var a=b.Images[0].Open();using var c=b.Images[1].Open();var canvas=new Bitmap(500,250);using var g=Graphics.FromImage(canvas);g.Clear(Color.White);DrawFit(g,a,new Rectangle(0,0,235,250));DrawFit(g,c,new Rectangle(265,0,235,250));thumbnail.Image=canvas;}}catch{detail.Text="Immagine non leggibile";}}
    internal static void DrawFit(Graphics g,Image image,Rectangle rect){var fit=DescriptionRules.Fit(image.Width,image.Height,rect.Width,rect.Height);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(image,new RectangleF(rect.X+(rect.Width-(float)fit.Width)/2,rect.Y+(rect.Height-(float)fit.Height)/2,(float)fit.Width,(float)fit.Height));}
    void Insert(IEnumerable<DescriptionBlock> blocks){int at=Selected<0?Blocks.Count:Selected+1;var values=blocks.ToList();Blocks.InsertRange(at,values);changed();RefreshData(at+values.Count-1);}
    void AddBlock(string kind){var b=new DescriptionBlock{Kind=kind,Width=Section==0?16:12};if(kind=="break"||EditDialog(b))Insert(new[]{b});}
    void Edit(){int i=Selected;if(i<0||i>=Blocks.Count||Blocks[i].Kind=="break")return;var b=JsonSerializer.Deserialize<DescriptionBlock>(JsonSerializer.Serialize(Blocks[i]))!;if(EditDialog(b)){Blocks[i]=b;changed();RefreshData(i);}}
    void MoveBlock(int direction){int i=Selected,j=i+direction;if(i<0||j<0||j>=Blocks.Count)return;(Blocks[i],Blocks[j])=(Blocks[j],Blocks[i]);changed();RefreshData(j);}
    void Delete(){int i=Selected;if(i<0||i>=Blocks.Count)return;if(MessageBox.Show(this,"Rimuovere il blocco dalla bozza? I file originali e i POS archiviati rimarranno invariati.","Rimuovi blocco",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;Blocks.RemoveAt(i);changed();RefreshData(i);}
    void Multi(){using var f=new OpenFileDialog{Multiselect=true,Filter="Immagini (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"};if(f.ShowDialog(this)!=DialogResult.OK)return;try{var b=f.FileNames.Select(p=>new DescriptionBlock{Kind="image",Width=Section==0?16:12,Images=new(){DescriptionImage.FromFile(p)}}).ToList();Insert(b);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Immagini",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    bool EditDialog(DescriptionBlock b){try{using var d=new BlockDialog(b);return d.ShowDialog(this)==DialogResult.OK;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Editor",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}}
    protected override void Dispose(bool disposing){if(disposing){var img=thumbnail.Image;thumbnail.Image=null;img?.Dispose();}base.Dispose(disposing);}
}
internal sealed class BlockDialog:Form
{
    readonly DescriptionBlock block;
    readonly Button ok;
    readonly RichEditor? rich;
    readonly TextBox? heading;
    readonly ComboBox? size;
    readonly ImageSlot[] slots=Array.Empty<ImageSlot>();
    public BlockDialog(DescriptionBlock b){block=b;Text=b.Kind switch{"text"=>"Modifica testo","heading"=>"Sottotitolo","pair"=>"Immagini affiancate",_=>"Immagine"};Font=UiTheme.Font(12);BackColor=UiTheme.Background;StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;ShowInTaskbar=false;var area=Screen.FromPoint(Cursor.Position).WorkingArea;Size=new Size(Math.Min(1000,area.Width-40),Math.Min(680,area.Height-40));MinimumSize=new Size(Math.Min(640,area.Width-40),Math.Min(400,area.Height-40));
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=60,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(8)};ok=DescriptionEditor.Cmd("Conferma",Accept,true);footer.Controls.Add(ok);var cancel=DescriptionEditor.Cmd("Annulla",()=>{DialogResult=DialogResult.Cancel;Close();});footer.Controls.Add(cancel);CancelButton=cancel;
        var body=new Panel{Dock=DockStyle.Fill,Padding=new Padding(12),BackColor=UiTheme.Background};Controls.Add(body);Controls.Add(footer);footer.BringToFront();
        if(b.Kind=="heading"){heading=new TextBox{Dock=DockStyle.Top,Text=b.Text,Font=UiTheme.Font(14,FontStyle.Bold)};body.Controls.Add(heading);return;}
        if(b.Kind=="text"){
            rich=new RichEditor{Dock=DockStyle.Fill,Font=UiTheme.Font(12),AcceptsTab=false,DetectUrls=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.White};if(b.Rtf.Length>0)rich.Rtf=b.Rtf;else rich.Text=b.Text;
            var tools=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};void Tool(string name,Action a)=>tools.Controls.Add(DescriptionEditor.Cmd(name,()=>{a();rich.Focus();}));
            Tool("Annulla",()=>rich.Undo());Tool("Ripristina",()=>rich.Redo());Tool("Grassetto",()=>rich.Toggle(FontStyle.Bold));Tool("Corsivo",()=>rich.Toggle(FontStyle.Italic));Tool("Sottolineato",()=>rich.Toggle(FontStyle.Underline));Tool("• Elenco",()=>rich.SelectionBullet=!rich.SelectionBullet);Tool("1. Elenco",()=>rich.Numbering());Tool("Normale",()=>{rich.SelectionBullet=false;rich.ClearNumbering();rich.SelectionFont=rich.Font;});
            var note=new Label{Dock=DockStyle.Bottom,Height=36,Text="Il testo sarà giustificato in Word. Incolla testo semplice e usa i comandi di formattazione.",ForeColor=UiTheme.Navy,TextAlign=ContentAlignment.MiddleLeft};body.Controls.Add(rich);body.Controls.Add(note);body.Controls.Add(tools);tools.BringToFront();note.BringToFront();return;
        }
        bool pair=b.Kind=="pair";var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=50};bar.Controls.Add(new Label{Text=pair?"Formato comune (7,5 cm per riquadro)":"Larghezza nel Word",AutoSize=true,Margin=new Padding(4,10,8,4)});size=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=130};size.Items.AddRange(pair?new object[]{"16:9","4:3","1:1"}:new object[]{"8 cm","12 cm","16 cm"});size.SelectedItem=pair?b.Ratio:b.Width+" cm";if(size.SelectedIndex<0)size.SelectedIndex=1;bar.Controls.Add(size);
        var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=pair?2:1,RowCount=1,Padding=new Padding(0,4,0,0)};slots=new ImageSlot[pair?2:1];for(int i=0;i<slots.Length;i++){table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/slots.Length));slots[i]=new ImageSlot(i<b.Images.Count?b.Images[i]:null,pair?(i==0?"Immagine sinistra":"Immagine destra"):"Immagine");table.Controls.Add(slots[i],i,0);}
        if(pair)bar.Controls.Add(DescriptionEditor.Cmd("Scambia",()=>{var a=slots[0].Value();var c=slots[1].Value();slots[0].Set(c);slots[1].Set(a);}));body.Controls.Add(table);body.Controls.Add(bar);bar.BringToFront();
    }
    void Accept(){try{if(heading!=null){if(string.IsNullOrWhiteSpace(heading.Text))throw new InvalidDataException("Inserisci il sottotitolo.");block.Text=heading.Text.Trim();}else if(rich!=null){if(string.IsNullOrWhiteSpace(rich.Text))throw new InvalidDataException("Inserisci il testo.");block.Text=rich.Text;block.Rtf=rich.Rtf??string.Empty;}else{var values=slots.Select(x=>x.Value()).ToList();if(values.Any(x=>x==null))throw new InvalidDataException("Carica tutte le immagini.");block.Images=values.Select(x=>x!).ToList();if(block.Kind=="pair")block.Ratio=size!.Text;else block.Width=int.Parse(size!.Text.Split(' ')[0]);}DialogResult=DialogResult.OK;Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Verifica contenuto",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}
internal sealed class ImageSlot:UserControl
{
    DescriptionImage? image;readonly PictureBox picture=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};readonly TextBox caption=new(){Dock=DockStyle.Bottom,Multiline=true,Height=70,ScrollBars=ScrollBars.Vertical};readonly Label name=new(){Dock=DockStyle.Top,Height=34,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    public ImageSlot(DescriptionImage? initial,string title){Dock=DockStyle.Fill;Padding=new Padding(7);BackColor=UiTheme.Alternate;var tools=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};tools.Controls.Add(DescriptionEditor.Cmd("Sfoglia…",Browse));tools.Controls.Add(DescriptionEditor.Cmd("Incolla immagine",Paste));var label=new Label{Text=title+" · Didascalia facoltativa",Dock=DockStyle.Bottom,Height=32,TextAlign=ContentAlignment.MiddleLeft};var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,70));tools.Dock=DockStyle.Fill;name.Dock=DockStyle.Fill;label.Dock=DockStyle.Fill;caption.Dock=DockStyle.Fill;layout.Controls.Add(tools,0,0);layout.Controls.Add(name,0,1);layout.Controls.Add(picture,0,2);layout.Controls.Add(label,0,3);layout.Controls.Add(caption,0,4);Controls.Add(layout);SetStyle(ControlStyles.Selectable,true);TabStop=true;Set(initial);picture.AllowDrop=true;picture.DragEnter+=(s,e)=>{if(e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};picture.DragDrop+=(s,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)LoadFile(files[0]);};picture.Click+=(s,e)=>Focus();}
    public DescriptionImage? Value()=>image==null?null:new DescriptionImage{Name=image.Name,Bytes=image.Bytes,Caption=caption.Text.Trim()};
    public void Set(DescriptionImage? value){image=value;var old=picture.Image;picture.Image=null;old?.Dispose();if(value!=null)picture.Image=value.Open();caption.Text=value?.Caption??"";name.Text=value?.Name??"Trascina un’immagine qui oppure usa Sfoglia / Incolla";}
    void Browse(){using var f=new OpenFileDialog{Filter="Immagini (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"};if(f.ShowDialog(this)==DialogResult.OK)LoadFile(f.FileName);}
    void LoadFile(string path){try{var next=DescriptionImage.FromFile(path);next.Caption=caption.Text;Set(next);}catch(Exception e){MessageBox.Show(this,e.Message,"Immagine",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    void Paste(){try{using var clip=Clipboard.GetImage();if(clip==null)throw new InvalidDataException("Negli appunti non è presente un’immagine.");var next=DescriptionImage.FromImage(clip,"Immagine_appunti.png");next.Caption=caption.Text;Set(next);}catch(Exception e){MessageBox.Show(this,e.Message,"Immagine",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Control|Keys.V)&&!caption.Focused&&Clipboard.ContainsImage()){Paste();return true;}return base.ProcessCmdKey(ref msg,keyData);}
    protected override void Dispose(bool disposing){if(disposing){var img=picture.Image;picture.Image=null;img?.Dispose();}base.Dispose(disposing);}
}
internal sealed class RichEditor:RichTextBox
{
    public void Toggle(FontStyle style){int start=SelectionStart,len=SelectionLength;var current=SelectionFont??Font;bool enable=(current.Style&style)==0;if(len==0){using var f=new Font(current,enable?current.Style|style:current.Style&~style);SelectionFont=f;return;}for(int i=start;i<start+len;i++){Select(i,1);var existing=SelectionFont??Font;using var f=new Font(existing,enable?existing.Style|style:existing.Style&~style);SelectionFont=f;}Select(start,len);}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Control|Keys.V)){if(Clipboard.ContainsText())SelectedText=Clipboard.GetText();return true;}return base.ProcessCmdKey(ref msg,keyData);}
    protected override void WndProc(ref Message m){if(m.Msg==0x302){if(Clipboard.ContainsText())SelectedText=Clipboard.GetText();return;}base.WndProc(ref m);}
    [StructLayout(LayoutKind.Sequential)] struct ParaFormat2{public uint cbSize,dwMask;public ushort wNumbering,wEffects;public int dxStartIndent,dxRightIndent,dxOffset;public ushort wAlignment;public short cTabCount;[MarshalAs(UnmanagedType.ByValArray,SizeConst=32)]public int[] rgxTabs;public int dySpaceBefore,dySpaceAfter,dyLineSpacing;public short sStyle;public byte bLineSpacingRule,bOutlineLevel;public ushort wShadingWeight,wShadingStyle,wNumberingStart,wNumberingStyle,wNumberingTab,wBorderSpace,wBorderWidth,wBorders;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,ref ParaFormat2 lp);
    public void Numbering()=>SetNumbering(2);public void ClearNumbering()=>SetNumbering(0);
    void SetNumbering(ushort value){var p=new ParaFormat2{cbSize=(uint)Marshal.SizeOf<ParaFormat2>(),dwMask=0x20|0x00400000|0x00800000|0x01000000,wNumbering=value,wNumberingStart=1,wNumberingStyle=0x200,wNumberingTab=360,rgxTabs=new int[32]};SendMessage(Handle,0x447,IntPtr.Zero,ref p);}
}
