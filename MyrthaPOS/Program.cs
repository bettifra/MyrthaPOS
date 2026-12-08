using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal static class Program
{
    [STAThread] static void Main(string[] args){if(args.Contains("--self-test",StringComparer.Ordinal)){Environment.ExitCode=SelfTests.Run();return;}ApplicationConfiguration.Initialize();try{Application.Run(new MainForm());}catch(Exception e){MessageBox.Show(e.ToString(),"MyrthaPOS Beta 0.9 - Dettagli errore",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
}
internal sealed partial class MainForm:Form
{
    readonly Layout layout=new(AppContext.BaseDirectory); PosData model=PosData.Empty();
    PosData catalog=PosData.Empty(),catalogBaseline=PosData.Empty();
    bool catalogMigrationPending;
    readonly Panel host=new(){Dock=DockStyle.Fill,Margin=Padding.Empty};
    readonly FlowLayoutPanel nav=new(){Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false,Padding=new Padding(10,4,10,4),Margin=Padding.Empty};
    readonly FlowLayoutPanel rubricNav=new(){Dock=DockStyle.Fill,WrapContents=false,AutoScroll=false,Padding=new Padding(10,4,10,4),Margin=Padding.Empty};
    RoundedButton? rubricButton;
    readonly Label projectName=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=false,UseMnemonic=false,Margin=Padding.Empty};
    readonly Label projectDetails=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=false,UseMnemonic=false,Margin=Padding.Empty};
    static readonly Dictionary<string,string> CardIcons=new(){["Dati_Cantiere"]="site",[DescriptionRules.Page]="word",["Dati_Sub"]="partners",["Dati_Lavoratori"]="people",["Dati_Chimici"]="chem",["Schede"]="jobs"};
    readonly Panel logoArea=new(){Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=UiTheme.Background};
    readonly PictureBox logoPicture=new(){SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent,TabStop=false};
    Image? logoImage;
    string LogoPath=>Path.Combine(Path.GetDirectoryName(layout.State)!,"logo.png");
    const int LogoWidth=320,LogoHeight=110;
    // Margine destro del riquadro Cantiere: padding pagina, scroll, margine e scrollbar.
    int logoRightInset=12+14+3+SystemInformation.VerticalScrollBarWidth;
    RoundedPanel? siteRightCard;
    readonly HashSet<string> changedRubrics=new(StringComparer.Ordinal);
    long lastEdit;
    long editVersion,autosaveVersion;
    System.Threading.Tasks.Task? autosaveTask;
    bool previewRunning;
    bool rubricOpen=false;
    string lastOperational="Dati_Cantiere";
    Action? fitBars;
    Action? fitProjectHeader;
    bool compactLayout;
    readonly ToolTip hints=new(){ShowAlways=true,AutoPopDelay=12000};
    // Font in pixel per la sola navigazione compatta: evita che il DPI elevato
    // consumi tutta l'altezza utile. I campi di lavoro conservano i font originali.
    readonly Font compactHeading=new("Segoe UI",25,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font compactDescription=new("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font compactProject=new("Segoe UI",24,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font compactCommand=new("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font compactTab=new("Segoe UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Font compactFooter=new("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
    readonly Font compactFooterBold=new("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
    string WindowPath=>Path.Combine(Path.GetDirectoryName(layout.State)!,"finestra.txt");
    bool restoreMaximized;
    bool lastMaximized;
    void RestoreWindow(){
        // Preferenza locale, separata dall'archivio POS. Ripristino sicuro anche
        // se la chiavetta viene utilizzata su un monitor differente.
        try{
            if(!File.Exists(WindowPath))return;
            var parts=File.ReadAllText(WindowPath).Split(';');
            if(parts.Length!=5||!int.TryParse(parts[0],out int x)||!int.TryParse(parts[1],out int y)||
               !int.TryParse(parts[2],out int w)||!int.TryParse(parts[3],out int h)||w<1||h<1)return;
            var saved=new Rectangle(x,y,w,h);
            var work=Screen.FromRectangle(saved).WorkingArea;
            w=Math.Clamp(w,MinimumSize.Width,Math.Max(MinimumSize.Width,work.Width));
            h=Math.Clamp(h,MinimumSize.Height,Math.Max(MinimumSize.Height,work.Height));
            x=Math.Clamp(x,work.Left,Math.Max(work.Left,work.Right-w));
            y=Math.Clamp(y,work.Top,Math.Max(work.Top,work.Bottom-h));
            StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(x,y,w,h);
            restoreMaximized=parts[4]=="1";
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
    }
    void SaveWindow(){
        try{
            var bounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            if(bounds.Width<1||bounds.Height<1)return;
            var tmp=WindowPath+".tmp";
            File.WriteAllText(tmp,string.Join(";",bounds.X,bounds.Y,bounds.Width,bounds.Height,(WindowState==FormWindowState.Maximized||(WindowState==FormWindowState.Minimized&&lastMaximized))?1:0));
            File.Move(tmp,WindowPath,true);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static bool IsRubric(string name)=>name.StartsWith("Rubrica_",StringComparison.Ordinal);
    readonly Dictionary<string,Panel> pages=new();
    readonly Dictionary<string,RoundedButton> navButtons=new();
    string active="";
    static readonly Dictionary<string,string> TabTitles=new(){
        ["Dati_Cantiere"]="Cantiere",[DescriptionRules.Page]="Descrizione lavori",["Dati_Sub"]="Subappaltatori",["Dati_Lavoratori"]="Lavoratori",
        ["Dati_Chimici"]="Prodotti chimici",["Schede"]="Lavorazioni",["Rubrica_PERSONALE"]="Personale aziendale",["Rubrica_SUB"]="Subappaltatori",["Rubrica_MANSIONI"]="Mansioni"};
    readonly Dictionary<string,Control> fields=new(); readonly Dictionary<string,DataGridView> grids=new();
    string[] WorkerRoles=>PersonnelRules.Options(catalog,model.Workers.Select(w=>PosData.Cell(w,1)));
    DataGridView? roleGrid;
    DescriptionEditor? descriptionEditor;
    readonly Dictionary<string,Label> fieldLabels=new();
    readonly Dictionary<string,RoundedPanel> fieldFrames=new();
    readonly Dictionary<string,Action> revealFields=new();
    bool validationAttempted;
    bool validationPending=true;
    static readonly Color InvalidColor=Color.FromArgb(180,71,71);
    static readonly object DraftRow=new();
    static bool DynamicGrid(string name)=>name is "Dati_Chimici" or "Rubrica_PERSONALE" or "Rubrica_SUB";
    static int DataColumns(string name)=>name=="Rubrica_PERSONALE"?3:name=="Rubrica_SUB"?10:4;
    static string WorkerGroup(string role)=>PersonnelRules.Group(role);
    static bool EmergencyRole(string role)=>PersonnelRules.Emergency(role);
    static string CellText(DataGridViewRow row,int i)=>(Convert.ToString(row.Cells[i].Value)??"").Trim();
    static bool Checked(DataGridViewRow row,int i)=>PosData.Yes(CellText(row,i));
    static bool HasName(DataGridViewRow row)=>CellText(row,0).Length>0;
    static bool IsDraft(DataGridViewRow row)=>ReferenceEquals(row.Tag,DraftRow);
    static bool HasData(string name,DataGridViewRow row)=>Enumerable.Range(0,name=="Dati_Chimici"?3:DataColumns(name)).Any(i=>CellText(row,i).Length>0);
    bool updatingDynamic;
    readonly Label[] workerSummary=new Label[4];
    Label? chemicalSummary;
    Action? refreshChemicalFilter,resetChemicalFilter;
    Label? workerHelp;
    Action? fitWorkerSummary;
    Button? endDateButton;
    readonly CheckBox sameCoordinator=new(){Text="CSP = CSE",AutoSize=true,Anchor=AnchorStyles.None,ForeColor=Navy,BackColor=Color.White,Font=UiTheme.Font(13,FontStyle.Bold),Margin=new Padding(8,0,8,0),Cursor=Cursors.Hand};
    bool coordinatorsLinked,changingCoordinator;
    static readonly (string Csp,string Cse)[] CoordinatorPairs={
        ("CSP","CSE"),("IVA_CSP","IVA_CSE"),("IND_CSP","IND_CSE"),("EMAIL_CSP","EMAIL_CSE"),("TEL_CSP","TEL_CSE")};
    static readonly (string Key,string Label)[] DigitsFields={
        ("GG_LAV","Durata presunta (gg)"),
        ("MAX_LAV","Num. max lavoratori"),("TEL_RUP_RL","Telefono RUP/RL"),("TEL_CSP","Telefono CSP"),("TEL_CSE","Telefono CSE"),("REVISIONE","Revisione")};
    void SyncCoordinator(){
        if(!coordinatorsLinked)return;
        foreach(var (source,target) in CoordinatorPairs)
            if(fields.TryGetValue(source,out var from)&&fields.TryGetValue(target,out var to)&&to.Text!=from.Text)to.Text=from.Text;
    }
    void ApplyCoordinatorLink(bool linked){
        coordinatorsLinked=linked;
        sameCoordinator.Checked=linked;
        foreach(var (_,target) in CoordinatorPairs){
            if(!fields.TryGetValue(target,out var control)||control is not TextBox editor)continue;
            editor.ReadOnly=linked;
            editor.BackColor=linked?Color.FromArgb(237,241,243):Color.White;
            if(editor.Parent is RoundedPanel frame)frame.BackColor=editor.BackColor;
        }
        SyncCoordinator();
    }
    void ChangeCoordinatorLink(){
        if(loading||changingCoordinator)return;
        changingCoordinator=true;
        try{
            bool requested=sameCoordinator.Checked;
            if(requested&&CoordinatorPairs.Any(pair=>!string.IsNullOrWhiteSpace(fields[pair.Cse].Text)&&fields[pair.Cse].Text!=fields[pair.Csp].Text)){
                if(MessageBox.Show(this,"I dati del CSE sono diversi da quelli del CSP. Vuoi sostituirli con i dati del CSP?","CSP = CSE",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                    sameCoordinator.Checked=coordinatorsLinked;return;
                }
            }
            ApplyCoordinatorLink(requested);Mark();
        }finally{changingCoordinator=false;}
    }
    string committedStart="";
    bool generating;
    static readonly CultureInfo Italian=CultureInfo.GetCultureInfo("it-IT");
    static bool TryWorkDate(string text,out DateTime date)=>DateTime.TryParseExact(text.Trim(),new[]{"d/M/yyyy","dd/MM/yyyy","yyyy-MM-dd"},Italian,DateTimeStyles.None,out date)&&date.Year>=1900&&date.Year<=9998;
    static bool ValidMoney(string text)=>MoneyTextBox.TryDigits(text,out _);
    void UpdateDateControls(){
        if(!fields.TryGetValue("I_LAV",out var start)||!fields.TryGetValue("F_LAV",out var end))return;
        bool startValid=TryWorkDate(start.Text,out var first),endValid=TryWorkDate(end.Text,out var last);
        start.ForeColor=string.IsNullOrWhiteSpace(start.Text)||startValid?Navy:Color.Firebrick;
        bool canEnd=startValid&&first.Date<new DateTime(9998,12,31);end.Enabled=canEnd;if(endDateButton!=null)endDateButton.Enabled=canEnd;
        end.ForeColor=string.IsNullOrWhiteSpace(end.Text)||(startValid&&endValid&&last.Date>first.Date)?Navy:Color.Firebrick;
    }
    void CommitWorkDate(TextBox editor,string key){
        if(loading)return;
        if(TryWorkDate(editor.Text,out var date))editor.Text=date.ToString("dd/MM/yyyy",Italian);
        if(key=="I_LAV"&&editor.Text!=committedStart){
            // Una variazione dell'inizio non deve lasciare una fine incompatibile.
            if(string.IsNullOrWhiteSpace(editor.Text)||TryWorkDate(editor.Text,out _)){
                committedStart=editor.Text;
                if(fields.TryGetValue("F_LAV",out var end)&&!string.IsNullOrWhiteSpace(end.Text)&&
                   (string.IsNullOrWhiteSpace(editor.Text)||(TryWorkDate(editor.Text,out var first)&&TryWorkDate(end.Text,out var last)&&last.Date<=first.Date))){
                    end.Text="";MessageBox.Show(this,"La data di fine lavori è stata azzerata. Seleziona una nuova data successiva all'inizio.","Date lavori",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
            }
        }
        UpdateDateControls();
        if(key=="DATA")editor.ForeColor=string.IsNullOrWhiteSpace(editor.Text)||TryWorkDate(editor.Text,out _)?Navy:Color.Firebrick;
        if(!string.IsNullOrWhiteSpace(editor.Text)){
            if(!TryWorkDate(editor.Text,out var selected))status.Text="Data non valida: usa il formato gg/mm/aaaa.";
            else if(key=="F_LAV"&&(!TryWorkDate(fields["I_LAV"].Text,out var firstDate)||selected.Date<=firstDate.Date))status.Text="La fine lavori deve essere successiva all'inizio.";
        }
    }
    List<string> DateAmountIssues(){
        var errors=new List<string>();string start=model.Get("I_LAV"),end=model.Get("F_LAV");
        bool hasStart=!string.IsNullOrWhiteSpace(start),hasEnd=!string.IsNullOrWhiteSpace(end);
        bool firstValid=TryWorkDate(start,out var first),lastValid=TryWorkDate(end,out var last);
        if(hasStart&&!firstValid)errors.Add("Data di inizio lavori non valida (gg/mm/aaaa).");
        if(hasEnd&&!lastValid)errors.Add("Data di fine lavori non valida (gg/mm/aaaa).");
        if(hasEnd&&!firstValid)errors.Add("Inserisci una data di inizio lavori valida prima della fine lavori.");
        if(firstValid&&lastValid&&last.Date<=first.Date)errors.Add("La data di fine lavori deve essere successiva alla data di inizio lavori.");
        foreach(var (key,label) in new[]{("EURO_LAV","Importo lavori"),("EURO_SIC","Oneri sicurezza")})
            if(!ValidMoney(model.Get(key)))errors.Add(label+": inserisci un importo intero non negativo, senza decimali.");
        if(!string.IsNullOrWhiteSpace(model.Get("DATA"))&&!TryWorkDate(model.Get("DATA"),out _))errors.Add("Data POS non valida (gg/mm/aaaa).");
        foreach(var (key,label) in DigitsFields)
            if(!DigitsTextBox.Valid(model.Get(key)))errors.Add(label+": inserisci soltanto cifre da 0 a 9, senza separatori.");
        return errors;
    }
    readonly ComboBox[] subs=new ComboBox[PosData.MaxSubs];
    readonly Label[] subLabels=new Label[PosData.MaxSubs];
    readonly ComboBox count=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=100};
    TableLayoutPanel? subTable; RoundedPanel? subCard;
    int subRowHeight=58,subHeaderHeight=50;
    Action? fitJobColumns;
    int SubCount=>Math.Max(0,count.SelectedIndex);
    readonly Label status=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Margin=Padding.Empty};
    readonly System.Windows.Forms.Timer timer=new(){Interval=1200}; bool loading=false; bool dirty=false;
    static readonly Color Navy=UiTheme.Navy,Teal=UiTheme.Teal,Bg=UiTheme.Background;
    static readonly string[] Labels={"Nome cantiere","Via / indirizzo","CAP e città","Data POS","Revisione","Direttore tecnico di cantiere","Telefono DT","Email DT","Capocantiere","Telefono CC","Email CC","Committente","RUP / Resp. Lav.","Indirizzo RUP/RL","Telefono RUP/RL","Email RUP/RL","CSP","Partita IVA CSP","Indirizzo CSP","Email CSP","Telefono CSP","CSE","Partita IVA CSE","Indirizzo CSE","Email CSE","Telefono CSE","Importo lavori (€)","Oneri sicurezza (€)","Inizio lavori","Durata presunta (gg)","Fine lavori","Num. max lavoratori","Descrizione revisione"};
    public MainForm(){// Dimensioni esplicite: evita la doppia riscalatura delle righe annidate.
        AutoScaleMode=AutoScaleMode.None;Text="MyrthaPOS | Editor di piani operativi di sicurezza per il settore piscine";
        var workArea=Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        MinimumSize=new Size(Math.Min(850,workArea.Width),Math.Min(680,workArea.Height));
        Size=new Size(Math.Min(1360,workArea.Width),Math.Min(900,workArea.Height));
        StartPosition=FormStartPosition.CenterScreen;Font=UiTheme.Font(12);BackColor=Bg;layout.Ensure();if(File.Exists(layout.State))model=PosData.Load(layout.State);
        if(File.Exists(layout.State)&&!File.Exists(layout.State+".beta08fix3.bak"))File.Copy(layout.State,layout.State+".beta08fix3.bak");
        if(!model.Fields.ContainsKey("REV_DESC"))model.Fields["REV_DESC"]=model.Get("REVISIONE")=="01"?"Prima emissione":"";
        catalog=File.Exists(PosCatalog.PathFor(layout))?PosData.Load(PosCatalog.PathFor(layout)):PosCatalog.From(model);
        // Prima migrazione: copia dei file originali, senza toccare i JSON storici.
        foreach(var file in new[]{layout.State,PosCatalog.PathFor(layout)})if(File.Exists(file)&&!File.Exists(file+".beta07.bak"))File.Copy(file,file+".beta07.bak");
        catalogMigrationPending=!catalog.PersonnelMigrated||!model.PersonnelMigrated||!File.Exists(PosCatalog.PathFor(layout));PersonnelRules.Migrate(model);PersonnelRules.Migrate(catalog);
        PersonnelRules.MergeWorkers(model,catalog.Personnel);model.Lookup();
        if(catalog.CustomRoles==null){foreach(var file in new[]{layout.State,PosCatalog.PathFor(layout)})if(File.Exists(file)&&!File.Exists(file+".beta08fix1.bak"))File.Copy(file,file+".beta08fix1.bak");PersonnelRules.EnsureRoles(catalog);PersonnelRules.EnsureRoles(model);foreach(var role in model.CustomRoles!)if(!catalog.CustomRoles!.Contains(role,StringComparer.OrdinalIgnoreCase))catalog.CustomRoles!.Add(role);catalogMigrationPending=true;}
        PersonnelRules.EnsureRoles(model);
        catalogBaseline=model.CatalogBaseline();
        RestoreWindow();
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=7,BackColor=Bg,Margin=Padding.Empty,Padding=Padding.Empty};
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,58)); // title
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,132)); // project and logo
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,62)); // commands
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,104)); // operational cards
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,0)); // optional directories
        shell.RowStyles.Add(new RowStyle(SizeType.Percent,100)); // pages
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,46));Controls.Add(shell);
        // Il sottotitolo resta nella barra blu, con un corpo distinto da MyrthaPOS.
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,BackColor=Navy,Margin=Padding.Empty,Padding=new Padding(18,0,16,0)};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var heading=new Label{AutoSize=true,Anchor=AnchorStyles.Left,Text="MyrthaPOS |",ForeColor=Color.White,Font=UiTheme.Font(22,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0,0,8,0),UseMnemonic=false};
        var headingDetails=new Label{Dock=DockStyle.Fill,Text="Editor di piani operativi di sicurezza per il settore piscine",ForeColor=Color.White,Font=new Font("Segoe UI",13),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=false,UseMnemonic=false,Margin=Padding.Empty};
        var version=new Label{AutoSize=true,Anchor=AnchorStyles.Right,Text="BETA 0.9 · FIX 7",ForeColor=Color.FromArgb(198,213,225),TextAlign=ContentAlignment.MiddleRight,Margin=new Padding(12,0,0,0)};
        header.Controls.Add(heading,0,0);header.Controls.Add(headingDetails,1,0);header.Controls.Add(version,2,0);shell.Controls.Add(header,0,0);shell.SetColumnSpan(header,2);
        // Due righe misurate sul testo reale: niente sovrapposizioni con la barra dei comandi.
        var hero=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(18,12,10,12),Margin=Padding.Empty,BackColor=Bg};
        hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        hero.RowStyles.Add(new RowStyle(SizeType.Absolute,54));hero.RowStyles.Add(new RowStyle(SizeType.Absolute,38));hero.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        projectName.Font=new Font("Segoe UI",22,FontStyle.Bold);projectName.ForeColor=Navy;hero.Controls.Add(projectName,0,0);
        projectDetails.Font=new Font("Segoe UI",12);projectDetails.ForeColor=Color.FromArgb(54,85,101);hero.Controls.Add(projectDetails,0,1);
        shell.Controls.Add(hero,0,1);
        logoArea.Controls.Add(logoPicture);logoArea.Resize+=(s,e)=>FitLogo();shell.Controls.Add(logoArea,1,1);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12,2,12,2),WrapContents=false,AutoScroll=false,Margin=Padding.Empty,BackColor=Bg};shell.Controls.Add(bar,0,2);shell.SetColumnSpan(bar,2);
        AddButton(bar,"Importa Excel",Import,icon:"excel",height:60);AddButton(bar,"Nuovo POS",Reset,icon:"erase",height:60);AddButton(bar,"Archivio POS",ShowArchive,icon:"folder",height:60);
        rubricButton=AddButton(bar,"Rubrica",ToggleRubric,icon:"book",height:60);
        AddButton(bar,"Logo",ShowLogoSettings,icon:"logo",height:60);AddButton(bar,"Genera POS Word",Generate,true,"word",height:60);
        nav.Padding=new Padding(12,4,12,6);nav.BackColor=Bg;rubricNav.BackColor=UiTheme.RubricSelection;rubricNav.Visible=false;host.BackColor=Bg;
        shell.Controls.Add(nav,0,3);shell.SetColumnSpan(nav,2);shell.Controls.Add(rubricNav,0,4);shell.SetColumnSpan(rubricNav,2);shell.Controls.Add(host,0,5);shell.SetColumnSpan(host,2);
        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=new Padding(14,4,14,4),BackColor=UiTheme.Selection,ForeColor=Navy};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        footer.Controls.Add(status,0,0);var footerVersion=new Label{Text="MyrthaPOS Beta 0.9 – FIX 7",Font=new Font("Segoe UI",10,FontStyle.Bold),AutoSize=true,Anchor=AnchorStyles.Right,TextAlign=ContentAlignment.MiddleRight,Margin=new Padding(12,0,0,0)};footer.Controls.Add(footerVersion,1,0);shell.Controls.Add(footer,0,6);shell.SetColumnSpan(footer,2);
        bool sizing=false;
        var normalHeading=heading.Font;var normalDescription=headingDetails.Font;var normalName=projectName.Font;var normalDetails=projectDetails.Font;var normalVersion=version.Font;var normalFooter=footerVersion.Font;
        var normalTabFont=UiTheme.Font(13,FontStyle.Bold);
        var commands=bar.Controls.Cast<RoundedButton>().ToArray();
        var fullCommandText=commands.Select(x=>x.Text).ToArray();
        var shortCommandText=new[]{"Importa","Nuovo POS","Archivio POS","Rubrica","Logo","Genera POS"};
        var commandWidths=commands.Select(x=>x.Width).ToArray();
        for(int i=0;i<commands.Length;i++){hints.SetToolTip(commands[i],fullCommandText[i]);commands[i].AccessibleName=fullCommandText[i];}
        hints.SetToolTip(headingDetails,headingDetails.Text);
        // Ripartizione esatta: margini inclusi e nessuna seconda riga.
        void FitRow(FlowLayoutPanel panel,int height, int[]? weights=null){
            var controls=panel.Controls.Cast<Control>().ToArray();if(controls.Length==0)return;
            int available=Math.Max(controls.Length,shell.ClientSize.Width-panel.Padding.Horizontal-controls.Sum(c=>c.Margin.Horizontal)-2);
            int totalWeight=weights?.Sum()??controls.Length,used=0,weightUsed=0;
            panel.SuspendLayout();try{
                for(int i=0;i<controls.Length;i++){
                    weightUsed+=weights?[i]??1;int target=available*weightUsed/totalWeight;
                    controls[i].Size=new Size(Math.Max(1,target-used),height);used=target;
                }
            }finally{panel.ResumeLayout(true);}
        }
        int RowHeight(FlowLayoutPanel panel)=>panel.Padding.Vertical+panel.Controls.Cast<Control>().Select(c=>c.Height+c.Margin.Vertical).DefaultIfEmpty(0).Max()+2;
        int LabelHeight(Label label,int width,int extra,int maxLines=2){
            int measured=TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,width),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
            return Math.Clamp(measured,label.Font.Height,label.Font.Height*maxLines)+extra;
        }
        void FitProject(){
            if(shell.ClientSize.Width<200)return;
            int available=Math.Max(1,shell.ClientSize.Width-(int)shell.ColumnStyles[1].Width-hero.Padding.Horizontal);
            int nameHeight=LabelHeight(projectName,available,compactLayout?5:12,compactLayout?1:2),detailsHeight=LabelHeight(projectDetails,available,compactLayout?5:12,compactLayout?1:2);
            int total=Math.Max(compactLayout?68:132,nameHeight+detailsHeight+hero.Padding.Vertical+2);
            hints.SetToolTip(projectName,projectName.Text);hints.SetToolTip(projectDetails,projectDetails.Text);
            if(hero.RowStyles[0].Height==nameHeight&&hero.RowStyles[1].Height==detailsHeight&&shell.RowStyles[1].Height==total)return;
            hero.SuspendLayout();try{
                hero.RowStyles[0].Height=nameHeight;hero.RowStyles[1].Height=detailsHeight;shell.RowStyles[1].Height=total;
            }finally{hero.ResumeLayout(true);}
            if(!sizing)shell.PerformLayout();
        }
        fitProjectHeader=FitProject;
        void FitBars(){if(sizing||shell.ClientSize.Width<200||WindowState==FormWindowState.Minimized)return;sizing=true;try{
            shell.SuspendLayout();
            int width=shell.ClientSize.Width,height=shell.ClientSize.Height;
            int navCount=Math.Max(1,nav.Controls.Count);
            int fullCardWidth=TabTitles.Where(x=>!IsRubric(x.Key)).Select(x=>TextRenderer.MeasureText(x.Value,normalTabFont).Width+30).DefaultIfEmpty(150).Max();
            int fullWidth=Math.Max(commandWidths.Sum()+commands.Sum(c=>c.Margin.Horizontal)+bar.Padding.Horizontal+4,fullCardWidth*navCount+nav.Controls.Cast<Control>().Sum(c=>c.Margin.Horizontal)+nav.Padding.Horizontal+4);
            compactLayout=width<fullWidth||height<850;
            heading.Font=compactLayout?compactHeading:normalHeading;headingDetails.Font=compactLayout?compactDescription:normalDescription;version.Font=compactLayout?compactFooter:normalVersion;
            headingDetails.AutoEllipsis=false;
            projectName.Font=compactLayout?compactProject:normalName;projectDetails.Font=compactLayout?compactDescription:normalDetails;
            projectName.AutoEllipsis=true;projectDetails.AutoEllipsis=true;
            status.Font=compactLayout?compactFooter:Font;footerVersion.Font=compactLayout?compactFooterBold:normalFooter;
            hero.Padding=compactLayout?new Padding(14,5,8,5):new Padding(18,12,10,12);
            int subtitleWidth=Math.Max(1,width-header.Padding.Horizontal-heading.GetPreferredSize(Size.Empty).Width-heading.Margin.Horizontal-version.GetPreferredSize(Size.Empty).Width-version.Margin.Horizontal);
            int subtitleHeight=TextRenderer.MeasureText(headingDetails.Text,headingDetails.Font,new Size(subtitleWidth,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
            shell.RowStyles[0].Height=Math.Max(compactLayout?40:58,Math.Max(subtitleHeight,Math.Max(heading.Font.Height,version.Font.Height))+(compactLayout?10:16));
            // Logo più piccolo nella modalità compatta; mantiene il bordo destro.
            shell.ColumnStyles[1].Width=logoImage==null?0:compactLayout?Math.Clamp(width/5,120,240):Math.Clamp(width-520,170,LogoWidth+logoRightInset+12);
            logoArea.Visible=logoImage!=null;
            FitProject();
            for(int i=0;i<commands.Length;i++){
                var button=commands[i];button.Text=compactLayout?shortCommandText[i]:fullCommandText[i];button.Font=compactLayout?compactCommand:Font;button.CompactToolbar=compactLayout;
            }
            FitRow(bar,compactLayout?46:Math.Max(60,Font.Height+16),compactLayout?null:commandWidths);
            foreach(var pair in navButtons.Where(x=>!IsRubric(x.Key))){
                var card=pair.Value;card.Font=compactLayout?compactTab:normalTabFont;card.CompactCard=compactLayout;
                string title=TabTitles[pair.Key];int available=Math.Max(1,(width-nav.Padding.Horizontal-navCount*card.Margin.Horizontal-2)/navCount-16);
                card.Text=compactLayout&&TextRenderer.MeasureText(title,card.Font).Width>available?pair.Key switch{"Dati_Chimici"=>"Chimici","Dati_Sub"=>"Subappalti",DescriptionRules.Page=>"Descrizione",_=>title}:title;
            }
            FitRow(nav,compactLayout?58:Math.Max(92,36+normalTabFont.Height+Font.Height+16));
            foreach(RoundedButton button in rubricNav.Controls){button.Font=compactLayout?compactCommand:normalTabFont;button.CompactToolbar=false;}
            FitRow(rubricNav,compactLayout?38:Math.Max(48,normalTabFont.Height+20));
            shell.RowStyles[2].Height=RowHeight(bar);shell.RowStyles[3].Height=RowHeight(nav);
            shell.RowStyles[4].Height=rubricOpen?RowHeight(rubricNav):0;
            shell.RowStyles[6].Height=compactLayout?30:Math.Max(46,Font.Height+20);
        }finally{shell.ResumeLayout(true);sizing=false;}FitLogo();fitWorkerSummary?.Invoke();}
        fitBars=FitBars;shell.ClientSizeChanged+=(s,e)=>FitBars();Shown+=(s,e)=>{if(restoreMaximized)WindowState=FormWindowState.Maximized;FitBars();};
        Resize+=(s,e)=>{if(WindowState!=FormWindowState.Minimized)lastMaximized=WindowState==FormWindowState.Maximized;};
        BuildSite();BuildDescription();BuildSubs();BuildGrid("Dati_Lavoratori",new[]{"Lavoratore","Mansione","Presente","Addetti emergenze"},new[]{2,3},"Seleziona i lavoratori e almeno un addetto alle emergenze presenti in cantiere.");BuildGrid("Dati_Chimici",new[]{"Sostanza","Produttore","Utilizzo","Seleziona"},new[]{3},"Seleziona i prodotti effettivamente utilizzati.");BuildGrid("Schede",new[]{"Seleziona","Nome file Word","Ordine","Descrizione lavorazione"},new[]{0},"Seleziona e ordina le lavorazioni previste. Doppio clic sul nome file per sceglierlo dalla cartella.",true);
        BuildGrid("Rubrica_PERSONALE",new[]{"Nome e cognome","Telefono","Email"},Array.Empty<int>(),"Anagrafica e recapiti del personale aziendale.");BuildGrid("Rubrica_SUB",new[]{"Ragione sociale","Indirizzo","CAP e città","Telefono","Email","Partita IVA","Datore di lavoro","RSPP","Medico competente","RLS"},Array.Empty<int>(),"Anagrafica delle imprese subappaltatrici.");
        BuildRolesPage();Populate();ShowPage("Dati_Cantiere");FitBars();
        Shown+=(s,e)=>{var notes=model.MigrationNotes.Concat(catalog.MigrationNotes).Distinct().ToList();if(notes.Count>0)MessageBox.Show(this,string.Join("\n",notes),"Verifica migrazione personale",MessageBoxButtons.OK,MessageBoxIcon.Warning);};
        // Il cambio pagina non scrive sulla USB. Autosalvataggio dopo una pausa di modifica.
        timer.Tick+=(s,e)=>{CompleteAutosave(false);if(dirty&&autosaveTask==null&&Environment.TickCount64-lastEdit>=900&&!grids.Values.Any(g=>g.IsCurrentCellInEditMode))Save(false);if(validationPending)RefreshValidationIndicators();};timer.Start();
        FormClosing+=(s,e)=>{if(generating||previewRunning){e.Cancel=true;return;}if((dirty||autosaveTask!=null||catalogMigrationPending||grids.Values.Any(g=>g.IsCurrentCellInEditMode)||!File.Exists(layout.State))&&!Save(true)){e.Cancel=true;return;}if(!e.Cancel)SaveWindow();};
        FormClosed+=(s,e)=>{timer.Stop();timer.Dispose();hints.Dispose();logoPicture.Image=null;logoImage?.Dispose();};
        status.Text=File.Exists(layout.State)?"Ultimo salvataggio: "+File.GetLastWriteTime(layout.State).ToString("dd/MM/yyyy HH:mm:ss"):"Prima apertura: importa il tuo Generatore_POS.xlsm.";
        if(File.Exists(LogoPath)){try{SetLogo(ReadLogo(LogoPath));}catch(Exception ex){status.Text="Logo non caricato: "+ex.Message;}}
    }
    void SetRubricOpen(bool open){
        if(rubricOpen==open)return;
        rubricOpen=open;rubricNav.Visible=open;
        if(rubricButton!=null){rubricButton.RubricStyle=open;rubricButton.BackColor=open?UiTheme.RubricAccent:Color.White;rubricButton.ForeColor=open?Color.White:Navy;
            var previous=rubricButton.Image;rubricButton.Image=ToolbarIcon("book",rubricButton.ForeColor);previous?.Dispose();rubricButton.Invalidate();}
        fitBars?.Invoke();
    }
    void ToggleRubric(){
        if(rubricOpen){if(IsRubric(active))ShowPage(lastOperational);else SetRubricOpen(false);}
        else ShowPage("Rubrica_PERSONALE");
    }
    void ShowPage(string name){
        if(active==name)return;
        if(!loading&&grids.TryGetValue(active,out var editing)&&!editing.EndEdit()){
            Error("Completa la modifica della cella prima di cambiare scheda.");return;
        }
        if(!loading&&DynamicGrid(active))CompactDynamic(active);
        // Aggiorna solo le rubriche realmente modificate; le pagine restano in memoria.
        if(!loading&&changedRubrics.Count>0){try{SyncRubricChoices();}catch(Exception ex){Error(ex.Message);return;}}
        var previous=active;
        host.SuspendLayout();
        try{
            if(IsRubric(name)){if(!rubricOpen)SetRubricOpen(true);}
            else {lastOperational=name;if(rubricOpen)SetRubricOpen(false);}
            if(pages.TryGetValue(previous,out var oldPage))oldPage.Hide();
            active=name;pages[name].Show();pages[name].BringToFront();
            if(navButtons.TryGetValue(previous,out var oldButton))SetNavAppearance(previous,oldButton,false);
            SetNavAppearance(name,navButtons[name],true);
        }finally{host.ResumeLayout(true);}
        if(name==DescriptionRules.Page)descriptionEditor?.RefreshData();
        if(name=="Dati_Lavoratori")FitWorkerColumns();
        RefreshValidationIndicators();
        if(name=="Schede")fitJobColumns?.Invoke();
        FitLogo();
    }
    void SetNavAppearance(string key,RoundedButton button,bool selected){
        if(IsRubric(key)){
            button.RubricStyle=true;button.BackColor=selected?UiTheme.RubricAccent:UiTheme.RubricIdle;
            button.ForeColor=selected?Color.White:UiTheme.RubricDark;
        }else{button.BackColor=selected?Teal:Color.White;button.ForeColor=selected?Color.White:Navy;}
        if(CardIcons.TryGetValue(key,out var icon)){var old=button.Image;button.Image=ToolbarIcon(icon,selected?Color.White:Teal);old?.Dispose();}
        button.Invalidate();
    }
    void RefreshProjectHeader(){
        string Get(string key)=>fields.TryGetValue(key,out var field)?field.Text.Trim():"";
        string name=Get("NOME_CANTIERE"),street=Get("VIA_CANTIERE"),city=Get("CITTA_CANTIERE"),revision=Get("REVISIONE");
        string address=string.Join(", ",new[]{street,city}.Where(x=>x.Length>0));
        projectName.Text=name.Length==0?"Nuovo cantiere":name;
        string details=address.Length>0?address:name.Length==0?"Inserisci i dati del cantiere per iniziare":"Indirizzo da inserire";
        if(revision.Length>0&&(name.Length>0||address.Length>0))details+=" · Revisione "+revision;
        if(!string.IsNullOrEmpty(model.ProjectId)&&model.BaseRevision.HasValue)details+=" · Archivio: base rev. "+model.BaseRevision.Value.ToString("D2");
        projectDetails.Text=details;
        fitProjectHeader?.Invoke();
        SetCounter("Dati_Cantiere",name.Length==0&&address.Length==0?"Da compilare":name.Length==0||street.Length==0||city.Length==0?"Dati parziali":"Anagrafica");
    }
    void SetCounter(string key,string text){if(navButtons.TryGetValue(key,out var button)&&button.Subtitle!=text){button.Subtitle=text;button.Invalidate();}}
    void RefreshSubCounter(){
        int requested=SubCount;int selected=subs.Take(requested).Count(x=>x!=null&&!string.IsNullOrWhiteSpace(x.Text));
        SetCounter("Dati_Sub",requested!=selected?$"{selected} di {requested} imprese":selected==1?"1 impresa":$"{selected} imprese");
    }
    void RefreshGridCounter(string name){
        if(!grids.TryGetValue(name,out var g))return;
        int check=name=="Dati_Lavoratori"?2:name=="Dati_Chimici"?3:name=="Schede"?0:-1;if(check<0)return;
        int required=name=="Schede"?1:0,n=0;
        foreach(DataGridViewRow row in g.Rows)if(!row.IsNewRow&&!IsDraft(row)&&!string.IsNullOrWhiteSpace(Convert.ToString(row.Cells[required].Value))&&PosData.Yes(Convert.ToString(row.Cells[check].Value)))n++;
        if(name=="Dati_Chimici"&&chemicalSummary!=null)chemicalSummary.Text=$"{g.Rows.Cast<DataGridViewRow>().Count(r=>!IsDraft(r)&&HasName(r))} prodotti in archivio · {n} selezionati per il POS";
        if(name=="Dati_Lavoratori")RefreshWorkerSummary();
        SetCounter(name,name=="Schede"?(n==1?"1 selezionata":$"{n} selezionate"):(n==1?"1 selezionato":$"{n} selezionati"));
    }
    void RefreshAllCounters(){RefreshProjectHeader();RefreshSubCounter();foreach(var name in new[]{"Dati_Lavoratori","Dati_Chimici","Schede"})RefreshGridCounter(name);}
    void FitLogo(){
        if(logoImage==null)return;
        // Misura il bordo esterno reale del primo riquadro, non il bordo dei campi
        // interni ne quello della finestra. Mantieni il margine anche negli altri tab.
        if(siteRightCard!=null&&siteRightCard.Visible&&siteRightCard.IsHandleCreated&&host.IsHandleCreated){
            int hostRight=host.PointToScreen(new Point(host.ClientSize.Width,0)).X;
            int cardRight=siteRightCard.PointToScreen(new Point(siteRightCard.Width,0)).X;
            int inset=hostRight-cardRight;
            if(inset>=0&&inset<host.ClientSize.Width/2)logoRightInset=inset;
        }
        int right=Math.Max(0,logoArea.ClientSize.Width-logoRightInset);
        int maxW=Math.Min(LogoWidth,Math.Max(0,right-10));
        int maxH=Math.Min(LogoHeight,Math.Max(0,logoArea.ClientSize.Height-16));
        if(maxW==0||maxH==0){logoPicture.SetBounds(0,0,0,0);return;}
        // Dimensiona il PictureBox sulle proporzioni effettive: anche un logo
        // verticale termina sullo stesso allineamento a destra, senza deformazioni.
        double scale=Math.Min((double)maxW/logoImage.Width,(double)maxH/logoImage.Height);
        int w=Math.Clamp((int)Math.Round(logoImage.Width*scale),1,maxW);
        int h=Math.Clamp((int)Math.Round(logoImage.Height*scale),1,maxH);
        logoPicture.SetBounds(right-w,Math.Max(0,(logoArea.ClientSize.Height-h)/2),w,h);
    }
    void SetLogo(Image? image){
        var old=logoImage;logoImage=image;logoPicture.Image=image;old?.Dispose();fitBars?.Invoke();FitLogo();logoPicture.Invalidate();
    }
    static Bitmap ReadLogo(string path){
        using var stream=File.OpenRead(path);
        if(stream.Length>20L*1024*1024)throw new InvalidDataException("Il file supera 20 MB.");
        using var source=Image.FromStream(stream,true,true);
        if(source.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Png.Guid&&source.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Jpeg.Guid)
            throw new InvalidDataException("Seleziona un'immagine PNG, JPG o JPEG.");
        if(source.Width<1||source.Height<1||(long)source.Width*source.Height>40000000L)
            throw new InvalidDataException("Dimensioni immagine non supportate (massimo 40 megapixel).");
        // Mantieni proporzioni e trasparenza; conserva una risoluzione adatta anche a monitor ad alta densita.
        // La dimensione che raggiunge per prima il limite determina il fattore di scala.
        double scale=Math.Min(1.0,Math.Min(1280.0/source.Width,440.0/source.Height));
        int w=Math.Max(1,(int)Math.Round(source.Width*scale)),h=Math.Max(1,(int)Math.Round(source.Height*scale));
        var result=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try{
            using var g=Graphics.FromImage(result);g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using var attributes=new System.Drawing.Imaging.ImageAttributes();attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source,new Rectangle(0,0,w,h),0,0,source.Width,source.Height,GraphicsUnit.Pixel,attributes);
            return result;
        }catch{result.Dispose();throw;}
    }
    void SaveLogo(Image image){
        string tmp=LogoPath+".tmp";
        try{image.Save(tmp,System.Drawing.Imaging.ImageFormat.Png);File.Move(tmp,LogoPath,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    void ShowLogoSettings(){
        var area=Screen.FromControl(this).WorkingArea;
        using var dialog=new Form{AutoScaleMode=AutoScaleMode.None,Text="Logo aziendale",StartPosition=FormStartPosition.CenterParent,Size=new Size(Math.Min(area.Width-24,Math.Max(720,Font.Height*35)),Math.Min(area.Height-24,Math.Max(540,Font.Height*24))),MinimumSize=new Size(Math.Min(area.Width-24,Math.Max(520,Font.Height*23)),Math.Min(area.Height-24,Math.Max(440,Font.Height*19))),BackColor=Bg,Font=Font,ShowInTaskbar=false,MinimizeBox=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(18),BackColor=Bg};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(42,Font.Height+20)));body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.AutoSize));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(112,2*(Font.Height+26))));dialog.Controls.Add(body);
        body.Controls.Add(new Label{Text="Logo aziendale",Dock=DockStyle.Fill,ForeColor=Navy,Font=new Font("Segoe UI",15,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0);
        var guidance=new Label{Text="Formati: PNG, JPG, JPEG. Dimensione consigliata: 320 × 110 px (o multipli, es. 640 × 220). Il logo viene adattato senza deformazioni o ritagli. Per la trasparenza scegli PNG.",AutoSize=true,Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(3,4,3,8)};body.Controls.Add(guidance,0,1);
        var frame=new RoundedPanel{Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(12),Margin=new Padding(0,4,0,4)};body.Controls.Add(frame,0,2);
        var preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};frame.Controls.Add(preview);
        void FitPreview(){int w=Math.Min(LogoWidth,Math.Max(0,frame.ClientSize.Width-24)),h=Math.Min(LogoHeight,Math.Max(0,frame.ClientSize.Height-24));preview.SetBounds((frame.ClientSize.Width-w)/2,(frame.ClientSize.Height-h)/2,w,h);}
        frame.Resize+=(s,e)=>FitPreview();FitPreview();
        var info=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(3,5,3,8)};body.Controls.Add(info,0,3);
        void FitText(){int w=Math.Max(100,body.ClientSize.Width-body.Padding.Horizontal-12);guidance.MaximumSize=new Size(w,0);info.MaximumSize=new Size(w,0);}
        body.SizeChanged+=(s,e)=>FitText();dialog.Shown+=(s,e)=>FitText();FitText();
        Image? candidate=logoImage==null?null:new Bitmap(logoImage);
        bool edited=false;
        void UpdatePreview(){preview.Image=candidate;info.Text=candidate==null?"Nessun logo impostato.":$"Anteprima: area massima {LogoWidth} × {LogoHeight} px — proporzioni originali.";}
        UpdatePreview();
        var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty,Padding=new Padding(0,4,0,0)};
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));actions.RowStyles.Add(new RowStyle(SizeType.Percent,50));actions.RowStyles.Add(new RowStyle(SizeType.Percent,50));body.Controls.Add(actions,0,4);
        AddButton(actions,"Carica logo",()=>{
            using var picker=new OpenFileDialog{Title="Seleziona il logo aziendale",Filter="Immagini PNG e JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",InitialDirectory=layout.Root,CheckFileExists=true};
            if(picker.ShowDialog(dialog)!=DialogResult.OK)return;
            var next=ReadLogo(picker.FileName);var old=candidate;candidate=next;edited=true;UpdatePreview();old?.Dispose();
        },icon:"logo",height:42);
        AddButton(actions,"Rimuovi",()=>{if(candidate==null)return;var old=candidate;candidate=null;edited=true;UpdatePreview();old.Dispose();},height:42);
        AddButton(actions,"Salva logo",()=>{
            if(edited){if(candidate==null){if(File.Exists(LogoPath))File.Delete(LogoPath);SetLogo(null);}else{SaveLogo(candidate);SetLogo(new Bitmap(candidate));}}
            dialog.DialogResult=DialogResult.OK;dialog.Close();
        },true,height:42);
        var cancel=AddButton(actions,"Annulla",()=>dialog.Close(),height:42);dialog.CancelButton=cancel;
        for(int i=0;i<actions.Controls.Count;i++){var button=actions.Controls[i];actions.SetCellPosition(button,new TableLayoutPanelCellPosition(i%2,i/2));button.Dock=DockStyle.Fill;button.MinimumSize=Size.Empty;}
        try{dialog.ShowDialog(this);}finally{preview.Image=null;candidate?.Dispose();}
    }
    static Bitmap ToolbarIcon(string icon,Color color){
        var image=new Bitmap(20,20);using var g=Graphics.FromImage(image);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var pen=new Pen(color,1.5f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        switch(icon){
            case "calendar":g.DrawRectangle(pen,3,5,14,13);g.DrawLine(pen,3,9,17,9);g.DrawLine(pen,7,2,7,7);g.DrawLine(pen,13,2,13,7);g.DrawLine(pen,6,12,8,12);g.DrawLine(pen,12,12,14,12);g.DrawLine(pen,6,15,8,15);break;
            case "excel":g.DrawRectangle(pen,3,2,14,16);g.DrawLine(pen,3,7,17,7);g.DrawLine(pen,3,12,17,12);g.DrawLine(pen,10,7,10,18);break;
            case "erase":g.DrawPolygon(pen,new[]{new Point(2,12),new Point(10,3),new Point(18,10),new Point(11,17),new Point(7,17)});g.DrawLine(pen,6,8,14,15);g.DrawLine(pen,11,17,19,17);break;
            case "word":g.DrawPolygon(pen,new[]{new Point(4,2),new Point(12,2),new Point(17,7),new Point(17,18),new Point(4,18)});g.DrawLines(pen,new[]{new Point(12,2),new Point(12,7),new Point(17,7)});g.DrawLine(pen,7,11,14,11);g.DrawLine(pen,7,14,14,14);break;
            case "logo":g.DrawRectangle(pen,2,3,16,14);g.DrawEllipse(pen,5,5,4,4);g.DrawLines(pen,new[]{new Point(3,14),new Point(8,10),new Point(11,13),new Point(15,8),new Point(18,12)});break;
            case "book":g.DrawRectangle(pen,3,2,14,16);g.DrawLine(pen,7,2,7,18);g.DrawLine(pen,10,7,14,7);g.DrawLine(pen,10,11,14,11);break;
            case "site":g.DrawRectangle(pen,4,3,12,15);g.DrawRectangle(pen,8,13,4,5);g.DrawLine(pen,7,7,9,7);g.DrawLine(pen,11,7,13,7);g.DrawLine(pen,7,10,9,10);g.DrawLine(pen,11,10,13,10);break;
            case "partners":g.DrawEllipse(pen,2,6,9,8);g.DrawEllipse(pen,9,6,9,8);break;
            case "people":g.DrawEllipse(pen,7,2,6,6);g.DrawArc(pen,4,9,12,10,180,180);g.DrawArc(pen,0,6,6,6,180,180);g.DrawArc(pen,14,6,6,6,180,180);break;
            case "chem":g.DrawLines(pen,new[]{new Point(7,2),new Point(13,2),new Point(12,3),new Point(12,8),new Point(17,17),new Point(3,17),new Point(8,8),new Point(8,3),new Point(7,2)});g.DrawLine(pen,6,12,14,12);break;
            case "jobs":g.DrawRectangle(pen,4,3,12,15);g.DrawRectangle(pen,8,1,4,4);g.DrawLines(pen,new[]{new Point(6,9),new Point(8,11),new Point(11,7)});g.DrawLine(pen,6,14,13,14);break;
            case "folder":g.DrawLines(pen,new[]{new Point(2,16),new Point(2,4),new Point(8,4),new Point(10,7),new Point(18,7),new Point(18,9)});g.DrawPolygon(pen,new[]{new Point(2,16),new Point(5,9),new Point(19,9),new Point(16,16)});break;
        }return image;
    }
    RoundedButton AddButton(Control p,string name,Action action,bool primary=false,string icon="",int height=60){
        var b=new RoundedButton{Text=name,AutoSize=false,Height=Math.Max(height,Font.Height+16),Width=TextRenderer.MeasureText(name,Font).Width+40+(icon.Length>0?24:0),Font=Font,BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Navy,Margin=new Padding(4)};
        b.FlatAppearance.BorderColor=Color.FromArgb(123,171,188);
        if(icon.Length>0){b.Image=ToolbarIcon(icon,b.ForeColor);b.TextImageRelation=TextImageRelation.ImageBeforeText;b.ImageAlign=ContentAlignment.MiddleLeft;b.TextAlign=ContentAlignment.MiddleCenter;}
        b.Click+=(s,e)=>{try{action();}catch(Exception ex){Error(ex.Message);}};p.Controls.Add(b);return b;
    }
    Panel Page(string name,string help){
        var t=new Panel{Name=name,Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(12,4,12,10),Visible=false};
        var l=new Label{Text=help,Dock=DockStyle.Top,Height=48,ForeColor=Navy,Font=new Font("Segoe UI",12,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
        t.Controls.Add(l);pages.Add(name,t);host.Controls.Add(t);
        bool card=!IsRubric(name);var f=UiTheme.Font(13,FontStyle.Bold);var b=new RoundedButton{Text=TabTitles[name],Font=f,Height=card?Math.Max(92,36+f.Height+Font.Height+16):Math.Max(48,f.Height+20),Width=card?170:TextRenderer.MeasureText(TabTitles[name],f).Width+40,BackColor=Color.White,ForeColor=Navy,Margin=new Padding(4),AccessibleName=TabTitles[name],CardMode=card};
        if(card){b.Subtitle="";b.Image=ToolbarIcon(CardIcons[name],Teal);}
        else{l.ForeColor=UiTheme.RubricDark;SetNavAppearance(name,b,false);}
        hints.SetToolTip(b,TabTitles[name]);b.Click+=(s,e)=>ShowPage(name);navButtons.Add(name,b);(IsRubric(name)?rubricNav:nav).Controls.Add(b);return t;
    }
    // Il calendario scrive nel TextBox esistente: importazione, reset, archivio e motore Word restano compatibili.
    void EnableSubs(){if(subTable==null||subCard==null)return;subTable.SuspendLayout();for(int i=0;i<PosData.MaxSubs;i++){bool visible=i<SubCount;subTable.RowStyles[i+1].Height=visible?subRowHeight:0;subs[i].Visible=visible;subLabels[i].Visible=visible;}subCard.Height=subRowHeight*(SubCount+1)+subHeaderHeight+subCard.Padding.Vertical+subTable.Padding.Vertical+4;subTable.ResumeLayout(true);}
    static void OpenFolder(string p)=>Process.Start(new ProcessStartInfo(p){UseShellExecute=true});
    static void Error(string s)=>MessageBox.Show(s,"Myrtha POS",MessageBoxButtons.OK,MessageBoxIcon.Warning);
}

// Campi di sole cifre: conservare gli zeri iniziali, senza conversioni numeriche.
// Eventuali valori non conformi caricati da vecchi archivi o Excel restano visibili e vanno corretti prima del POS.
internal sealed class DigitsTextBox:TextBox
{
    internal static bool Valid(string value)=>value.All(c=>c>='0'&&c<='9');
    public DigitsTextBox(){ImeMode=ImeMode.Disable;}
    protected override void OnTextChanged(EventArgs e){ForeColor=Valid(Text)?Color.FromArgb(20,54,72):Color.Firebrick;base.OnTextChanged(e);}
    protected override void OnKeyPress(KeyPressEventArgs e){
        if(!char.IsControl(e.KeyChar)&&(e.KeyChar<'0'||e.KeyChar>'9')){e.Handled=true;System.Media.SystemSounds.Beep.Play();}
        base.OnKeyPress(e);
    }
    void PasteDigits(){
        if(ReadOnly)return;
        try{
            if(Clipboard.ContainsText()){
                string text=Clipboard.GetText();
                if(Valid(text))SelectedText=text;
                else MessageBox.Show(FindForm(),"Sono ammesse soltanto le cifre da 0 a 9, senza spazi o altri caratteri.","Valore non valido",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }catch(System.Runtime.InteropServices.ExternalException){System.Media.SystemSounds.Beep.Play();}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==(Keys.Control|Keys.V)||keyData==(Keys.Shift|Keys.Insert)){PasteDigits();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void WndProc(ref Message m){
        const int Paste=0x0302;
        if(m.Msg==Paste){PasteDigits();return;}
        base.WndProc(ref m);
    }
}

// Controllo importi: i punti sono solo separatori di migliaia, mai separatori decimali.
internal sealed class MoneyTextBox:TextBox
{
    static readonly CultureInfo Italian=CultureInfo.GetCultureInfo("it-IT");
    static bool Digit(char c)=>c>='0'&&c<='9';
    internal static bool TryDigits(string input,out string digits){
        string value=input.Trim();digits="";if(value.Length==0)return true;
        bool plain=value.All(Digit);
        if(!plain&&!System.Text.RegularExpressions.Regex.IsMatch(value,@"^[0-9]{1,3}(\.[0-9]{3})+$"))return false;
        digits=value.Replace(".","");
        return decimal.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out _);
    }
    static string FormatDigits(string digits){
        if(digits.Length==0)return "";
        return decimal.Parse(digits,NumberStyles.None,CultureInfo.InvariantCulture).ToString("N0",Italian);
    }
    internal void LoadAmount(string value){Text=TryDigits(value,out var digits)?FormatDigits(digits):value;}
    protected override void OnTextChanged(EventArgs e){ForeColor=TryDigits(Text,out _)?Color.FromArgb(20,54,72):Color.Firebrick;base.OnTextChanged(e);}
    bool ReplaceDigits(string insertion,bool back=false,bool delete=false){
        int start=SelectionStart,length=SelectionLength;
        if(!TryDigits(Text,out var digits)){
            if(start!=0||length!=TextLength){SelectAll();System.Media.SystemSounds.Beep.Play();return false;}
            digits="";start=0;length=0;
        }
        int a=Text.Take(start).Count(Digit),b=Text.Take(start+length).Count(Digit);
        a=Math.Min(a,digits.Length);b=Math.Min(b,digits.Length);
        if(back&&a==b&&a>0)a--;if(delete&&a==b&&b<digits.Length)b++;
        string next=digits[..a]+insertion+digits[b..];int position=a+insertion.Length;
        if(!TryDigits(next,out _)){System.Media.SystemSounds.Beep.Play();return false;}
        string formatted=FormatDigits(next);Text=formatted;
        int remaining=Math.Min(position,formatted.Count(Digit)),caret=0;
        while(caret<formatted.Length&&remaining>0){if(Digit(formatted[caret]))remaining--;caret++;}
        SelectionStart=caret;SelectionLength=0;return true;
    }
    protected override void OnKeyPress(KeyPressEventArgs e){
        if(Digit(e.KeyChar)){ReplaceDigits(e.KeyChar.ToString());e.Handled=true;}
        else if(!char.IsControl(e.KeyChar)){e.Handled=true;System.Media.SystemSounds.Beep.Play();}
        base.OnKeyPress(e);
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(!e.Alt&&(e.KeyCode==Keys.Back||e.KeyCode==Keys.Delete)&&!e.Shift){
            if(e.Control){if(e.KeyCode==Keys.Back){int n=SelectionStart;Select(0,n+SelectionLength);}else Select(SelectionStart,TextLength-SelectionStart);}
            ReplaceDigits("",back:e.KeyCode==Keys.Back,delete:e.KeyCode==Keys.Delete);e.Handled=true;e.SuppressKeyPress=true;
        }
        base.OnKeyDown(e);
    }
    protected override void WndProc(ref Message m){
        const int Paste=0x0302,Cut=0x0300,Clear=0x0303;
        if(m.Msg==Paste){
            try{if(Clipboard.ContainsText()){
                string value=Clipboard.GetText();
                if(TryDigits(value,out var digits)&&digits.Length>0)ReplaceDigits(digits);
                else MessageBox.Show(FindForm(),"Incolla un importo intero non negativo, senza decimali (es. 270.000).","Importo non valido",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }}catch(System.Runtime.InteropServices.ExternalException){System.Media.SystemSounds.Beep.Play();}return;
        }
        if(m.Msg==Cut||m.Msg==Clear){if(SelectionLength>0){if(m.Msg==Cut){try{Clipboard.SetText(SelectedText);}catch(System.Runtime.InteropServices.ExternalException){return;}}ReplaceDigits("");}return;}
        base.WndProc(ref m);
    }
}

internal static class RoundedGeometry
{
    public static GraphicsPath Path(Rectangle r,int radius){var path=new GraphicsPath();int d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;}
}
internal sealed class RoundedPanel:Panel
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Radius{get;set;}=10;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor{get;set;}=Color.FromArgb(157,187,199);
    public RoundedPanel(){DoubleBuffered=true;ResizeRedraw=true;}
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(Width>2&&Height>2){using var path=RoundedGeometry.Path(new Rectangle(0,0,Width,Height),Radius);var old=Region;Region=new Region(path);old?.Dispose();}Invalidate();}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Width<3||Height<3)return;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using var path=RoundedGeometry.Path(new Rectangle(0,0,Width-1,Height-1),Radius);using var pen=new Pen(BorderColor);e.Graphics.DrawPath(pen,path);}
}
internal sealed class RoundedButton:Button
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool CardMode{get;set;}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Subtitle{get;set;}="";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool CompactCard{get;set;}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool CompactToolbar{get;set;}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool RubricStyle{get;set;}
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool WrapText{get;set;}
    bool hovering;
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovering=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovering=false;Invalidate();}
    public RoundedButton(){Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseVisualStyleBackColor=false;}
    protected override void OnPaint(PaintEventArgs e){if(Width<3||Height<3)return;var g=e.Graphics;g.Clear(Parent?.BackColor??Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;using var path=RoundedGeometry.Path(new Rectangle(0,0,Width-1,Height-1),Math.Max(4,(int)Math.Round((CardMode?12:8)*DeviceDpi/96f)));
        bool selected=ForeColor==Color.White;
        Color hover=RubricStyle?(selected?UiTheme.RubricDark:UiTheme.RubricSelection):(selected?Color.FromArgb(0,110,140):Color.FromArgb(240,248,251));
        Color fill=!Enabled?Color.FromArgb(237,241,243):hovering?hover:BackColor;
        using var brush=new SolidBrush(fill);using var pen=new Pen(!Enabled?Color.FromArgb(165,190,201):selected?BackColor:RubricStyle?UiTheme.RubricAccent:Color.FromArgb(165,190,201));g.FillPath(brush,path);g.DrawPath(pen,path);
        if(CardMode&&CompactCard){
            var flagsCompact=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            int x=8,titleHeight=Font.Height+4;
            int titleY=5;int available=Width-2*x;
            if(Image!=null&&TextRenderer.MeasureText(Text,Font).Width+22<=available){g.DrawImage(Image,new Rectangle(x,titleY+2,16,16));x+=20;}
            TextRenderer.DrawText(g,Text,Font,new Rectangle(x,titleY,Math.Max(1,Width-x-7),titleHeight),ForeColor,flagsCompact);
            using var smallCompact=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
            TextRenderer.DrawText(g,Subtitle,smallCompact,new Rectangle(8,titleY+titleHeight,Math.Max(1,Width-16),Math.Max(1,Height-titleY-titleHeight-4)),selected?Color.FromArgb(224,241,246):Color.FromArgb(84,112,128),flagsCompact);
            if(Focused&&ShowFocusCues){var focus=ClientRectangle;focus.Inflate(-4,-4);ControlPaint.DrawFocusRectangle(g,focus,ForeColor,fill);}return;
        }
        if(CompactToolbar){
            var flagsCompact=TextFormatFlags.SingleLine|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            int iconHeight=Image==null?0:16;
            if(Image!=null)g.DrawImage(Image,new Rectangle((Width-16)/2,3,16,16));
            TextRenderer.DrawText(g,Text,Font,new Rectangle(4,iconHeight+3,Math.Max(1,Width-8),Math.Max(1,Height-iconHeight-6)),ForeColor,flagsCompact);
            if(Focused&&ShowFocusCues){var focus=ClientRectangle;focus.Inflate(-4,-4);ControlPaint.DrawFocusRectangle(g,focus,ForeColor,fill);}return;
        }
        if(CardMode){
            int x=13;if(Image!=null)g.DrawImage(Image,new Rectangle(x,9,24,24));
            var textFlags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g,Text,Font,new Rectangle(x,35,Math.Max(1,Width-2*x),Math.Max(25,Font.Height+4)),ForeColor,textFlags);
            using var small=new Font("Segoe UI",10);TextRenderer.DrawText(g,Subtitle,small,new Rectangle(x,35+Math.Max(25,Font.Height+4)+1,Math.Max(1,Width-2*x),Math.Max(23,small.Height+3)),selected?Color.FromArgb(224,241,246):Color.FromArgb(84,112,128),textFlags);
            if(Focused&&ShowFocusCues){var focus=ClientRectangle;focus.Inflate(-5,-5);ControlPaint.DrawFocusRectangle(g,focus,ForeColor,fill);}return;
        }
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|(WrapText?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        flags|=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextAlign==ContentAlignment.MiddleRight?TextFormatFlags.Right:TextFormatFlags.HorizontalCenter;
        var area=new Rectangle(Padding.Left,Padding.Top,Math.Max(1,Width-Padding.Horizontal),Math.Max(1,Height-Padding.Vertical));
        if(Image!=null){int tw=string.IsNullOrEmpty(Text)?0:TextRenderer.MeasureText(Text,Font).Width;int gap=tw==0?0:6;int x=Math.Max(4,(Width-Image.Width-gap-tw)/2);g.DrawImage(Image,x,(Height-Image.Height)/2,Image.Width,Image.Height);area=new Rectangle(x+Image.Width+gap,0,Math.Max(1,Width-x-Image.Width-gap-6),Height);}
        if(!string.IsNullOrEmpty(Text))TextRenderer.DrawText(g,Text,Font,area,Enabled?ForeColor:Color.FromArgb(135,148,155),flags);
        if(Focused&&ShowFocusCues){var r=ClientRectangle;r.Inflate(-5,-5);if(r.Width>0&&r.Height>0)ControlPaint.DrawFocusRectangle(g,r,ForeColor,fill);}}

}
