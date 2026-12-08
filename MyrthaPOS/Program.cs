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
internal sealed class MainForm:Form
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
    Action? refreshChemicalFilter;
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
        AutoScaleMode=AutoScaleMode.None;Text="MyrthaPOS | Generatore di piani operativi di sicurezza";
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
        var headingDetails=new Label{Dock=DockStyle.Fill,Text="Generatore di piani operativi di sicurezza",ForeColor=Color.White,Font=new Font("Segoe UI",13),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=false,UseMnemonic=false,Margin=Padding.Empty};
        var version=new Label{AutoSize=true,Anchor=AnchorStyles.Right,Text="BETA 0.9",ForeColor=Color.FromArgb(198,213,225),TextAlign=ContentAlignment.MiddleRight,Margin=new Padding(12,0,0,0)};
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
        footer.Controls.Add(status,0,0);var footerVersion=new Label{Text="MyrthaPOS Beta 0.9",Font=new Font("Segoe UI",10,FontStyle.Bold),AutoSize=true,Anchor=AnchorStyles.Right,TextAlign=ContentAlignment.MiddleRight,Margin=new Padding(12,0,0,0)};footer.Controls.Add(footerVersion,1,0);shell.Controls.Add(footer,0,6);shell.SetColumnSpan(footer,2);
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
            headingDetails.AutoEllipsis=true;
            projectName.Font=compactLayout?compactProject:normalName;projectDetails.Font=compactLayout?compactDescription:normalDetails;
            projectName.AutoEllipsis=true;projectDetails.AutoEllipsis=true;
            status.Font=compactLayout?compactFooter:Font;footerVersion.Font=compactLayout?compactFooterBold:normalFooter;
            hero.Padding=compactLayout?new Padding(14,5,8,5):new Padding(18,12,10,12);
            shell.RowStyles[0].Height=compactLayout?Math.Max(40,heading.Font.Height+10):Math.Max(58,Math.Max(heading.Font.Height,Math.Max(headingDetails.Font.Height,version.Font.Height))+16);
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
        BuildSite();BuildDescription();BuildSubs();BuildGrid("Dati_Lavoratori",new[]{"Lavoratore","Mansione","Presente","Addetti emergenze"},new[]{2,3},"Seleziona i lavoratori presenti in cantiere.");BuildGrid("Dati_Chimici",new[]{"Sostanza","Produttore","Utilizzo","Seleziona"},new[]{3},"Seleziona i prodotti effettivamente utilizzati.");BuildGrid("Schede",new[]{"Seleziona","Nome file Word","Ordine","Titolo scheda"},new[]{0},"Seleziona e ordina le schede. Doppio clic sul nome file per sceglierlo dalla cartella.",true);
        BuildGrid("Rubrica_PERSONALE",new[]{"Nome e cognome","Telefono","Email"},Array.Empty<int>(),"Anagrafica e recapiti del personale aziendale.");BuildGrid("Rubrica_SUB",new[]{"Ragione sociale","Indirizzo","CAP e città","Telefono","Email","Partita IVA","Datore di lavoro","RSPP","Medico competente","RLS"},Array.Empty<int>(),"Anagrafica delle imprese subappaltatrici.");
        BuildRolesPage();Populate();ShowPage("Dati_Cantiere");FitBars();
        Shown+=(s,e)=>{var notes=model.MigrationNotes.Concat(catalog.MigrationNotes).Distinct().ToList();if(notes.Count>0)MessageBox.Show(this,string.Join("\n",notes),"Verifica migrazione personale",MessageBoxButtons.OK,MessageBoxIcon.Warning);};
        // Il cambio pagina non scrive sulla USB. Autosalvataggio dopo una pausa di modifica.
        timer.Tick+=(s,e)=>{if(dirty&&Environment.TickCount64-lastEdit>=900&&!grids.Values.Any(g=>g.IsCurrentCellInEditMode))Save(false);if(validationPending)RefreshValidationIndicators();};timer.Start();
        FormClosing+=(s,e)=>{if(generating){e.Cancel=true;return;}if((dirty||catalogMigrationPending||grids.Values.Any(g=>g.IsCurrentCellInEditMode)||!File.Exists(layout.State))&&!Save(true)){e.Cancel=true;return;}if(!e.Cancel)SaveWindow();};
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
        else SetRubricOpen(true);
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
        using var dialog=new Form{Text="Logo aziendale",StartPosition=FormStartPosition.CenterParent,Size=new Size(650,460),MinimumSize=new Size(570,420),BackColor=Bg,Font=Font,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(18),BackColor=Bg};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute,42));body.RowStyles.Add(new RowStyle(SizeType.Absolute,78));
        body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,34));body.RowStyles.Add(new RowStyle(SizeType.Absolute,64));dialog.Controls.Add(body);
        body.Controls.Add(new Label{Text="Logo aziendale",Dock=DockStyle.Fill,ForeColor=Navy,Font=new Font("Segoe UI",15,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft},0,0);
        body.Controls.Add(new Label{Text="Formati: PNG, JPG, JPEG. Dimensione consigliata: 320 × 110 px (o multipli, es. 640 × 220). Il logo viene adattato automaticamente senza deformazioni o ritagli. Per la trasparenza scegli PNG.",Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft},0,1);
        var frame=new RoundedPanel{Dock=DockStyle.Fill,BackColor=Bg,Padding=new Padding(12),Margin=new Padding(0,4,0,4)};body.Controls.Add(frame,0,2);
        var preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};frame.Controls.Add(preview);
        void FitPreview(){int w=Math.Min(LogoWidth,Math.Max(0,frame.ClientSize.Width-24)),h=Math.Min(LogoHeight,Math.Max(0,frame.ClientSize.Height-24));preview.SetBounds((frame.ClientSize.Width-w)/2,(frame.ClientSize.Height-h)/2,w,h);}
        frame.Resize+=(s,e)=>FitPreview();FitPreview();
        var info=new Label{Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft};body.Controls.Add(info,0,3);
        Image? candidate=logoImage==null?null:new Bitmap(logoImage);
        bool edited=false;
        void UpdatePreview(){preview.Image=candidate;info.Text=candidate==null?"Nessun logo impostato.":$"Anteprima: area massima {LogoWidth} × {LogoHeight} px — proporzioni originali.";}
        UpdatePreview();
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,4,0,0)};body.Controls.Add(actions,0,4);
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
    RoundedButton AddButton(FlowLayoutPanel p,string name,Action action,bool primary=false,string icon="",int height=60){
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
    void BuildDescription(){
        var page=Page(DescriptionRules.Page,"Descrizione dei lavori, attività oggetto dell’appalto e subappalto");
        descriptionEditor=new DescriptionEditor(()=>model,Mark,()=>SubCount,()=>subs.Take(SubCount).Where(c=>c!=null&&!string.IsNullOrWhiteSpace(c.Text)).Select(c=>c.Text).ToArray(),PreviewDescription,()=>ShowPage("Dati_Sub"));
        page.Controls.Add(descriptionEditor);descriptionEditor.BringToFront();
    }
    void PreviewDescription(int section){
        if(!Save(true))return;
        if(section==2&&DescriptionRules.Declaration(model.Description.SubMode).Length==0){Error("Dichiara prima la modalità di subappalto.");return;}
        try{UseWaitCursor=true;string path=DescriptionWord.Preview(model,layout,section);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        catch(Exception ex){Error("Anteprima Word: "+ex.Message);}finally{UseWaitCursor=false;}
    }
    void ChooseWorkDate(TextBox editor,string key){
        var italian=Italian;DateTime today=DateTime.Today,chosen=today,min=new(1900,1,1),max=new(9998,12,31);
        if(key=="F_LAV"){
            if(!TryWorkDate(fields["I_LAV"].Text,out var first)||first.Date>=max){Error("Inserisci prima una data di inizio lavori valida.");return;}
            min=first.Date.AddDays(1);
        }
        if(TryWorkDate(editor.Text,out var existing))chosen=existing.Date;
        if(chosen<min)chosen=min;if(chosen>max)chosen=max;
        DateTime month=new(chosen.Year,chosen.Month,1);
        var work=Screen.FromControl(editor).WorkingArea;
        float dpi=Math.Max(1f,editor.DeviceDpi/96f);int Scale(int v)=>(int)Math.Ceiling(v*dpi);
        // Calendario disegnato con normali pulsanti WinForms, senza vincoli dimensionali del MonthCalendar nativo.
        using var dialog=new Form{Text="Seleziona data",StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.None,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,BackColor=Bg,Font=new Font("Segoe UI",12),ClientSize=new Size(Math.Min(Scale(424),Math.Max(280,work.Width-40)),Math.Min(Scale(472),Math.Max(330,work.Height-70)))};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(Scale(12)),BackColor=Bg};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute,Scale(44)));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Scale(30)));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Scale(40)));body.RowStyles.Add(new RowStyle(SizeType.Absolute,Scale(48)));dialog.Controls.Add(body);
        RoundedButton B(string text,bool primary=false)=>new(){Text=text,Dock=DockStyle.Fill,Font=dialog.Font,BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Navy,Margin=new Padding(Scale(2)),AccessibleName=text};
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Scale(48)));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Scale(48)));top.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(top,0,0);
        var prev=B("‹");var next=B("›");var title=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Navy,Font=new Font("Segoe UI",13,FontStyle.Bold),Margin=Padding.Empty};top.Controls.Add(prev,0,0);top.Controls.Add(title,1,0);top.Controls.Add(next,2,0);
        var weekdays=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=7,RowCount=1,Margin=Padding.Empty};for(int c=0;c<7;c++){weekdays.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/7));weekdays.Controls.Add(new Label{Text=new[]{"Lu","Ma","Me","Gi","Ve","Sa","Do"}[c],Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Navy,Margin=Padding.Empty},c,0);}body.Controls.Add(weekdays,0,1);
        var days=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=7,RowCount=6,Margin=Padding.Empty};for(int c=0;c<7;c++)days.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/7));for(int r=0;r<6;r++)days.RowStyles.Add(new RowStyle(SizeType.Percent,100f/6));body.Controls.Add(days,0,2);
        var todayBar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};todayBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Scale(105)));todayBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.Controls.Add(todayBar,0,3);
        var goToday=B("Oggi");var dateLabel=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Navy,Margin=Padding.Empty};todayBar.Controls.Add(goToday,0,0);todayBar.Controls.Add(dateLabel,1,0);
        var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));body.Controls.Add(actions,0,4);
        var cancel=B("Annulla");cancel.DialogResult=DialogResult.Cancel;var confirm=B("Conferma",true);confirm.DialogResult=DialogResult.OK;actions.Controls.Add(cancel,0,0);actions.Controls.Add(confirm,1,0);dialog.CancelButton=cancel;dialog.AcceptButton=confirm;
        var dayButtons=new RoundedButton[42];for(int i=0;i<42;i++){var b=B("");dayButtons[i]=b;days.Controls.Add(b,i%7,i/7);b.Click+=(sender,e)=>{if(b.Tag is DateTime date){chosen=date;month=new DateTime(date.Year,date.Month,1);Render();}};}
        void Render(){
            title.Text=italian.TextInfo.ToTitleCase(month.ToString("MMMM yyyy",italian));int offset=((int)month.DayOfWeek+6)%7;var first=month.AddDays(-offset);
            for(int i=0;i<42;i++){
                var date=first.AddDays(i);var b=dayButtons[i];b.Tag=date;b.Enabled=date>=min&&date<=max;b.Text=date.Day.ToString();b.AccessibleName=date.ToString("dd/MM/yyyy",italian);
                bool selected=date==chosen&&b.Enabled,isToday=date==today;
                b.BackColor=!b.Enabled?(isToday?Color.FromArgb(218,231,236):Color.FromArgb(241,243,244)):selected?Teal:isToday?Color.FromArgb(207,227,235):Color.White;
                b.ForeColor=!b.Enabled?Color.FromArgb(160,172,177):selected?Color.White:date.Month==month.Month?Navy:Color.FromArgb(130,150,160);b.Invalidate();
            }
            dateLabel.Text="Oggi: "+today.ToString("dd/MM/yyyy",italian);
            prev.Enabled=month>new DateTime(1900,1,1);next.Enabled=month<new DateTime(9998,12,1);
            confirm.Enabled=chosen>=min&&chosen<=max;
        }
        prev.Click+=(s,e)=>{month=month.AddMonths(-1);Render();};next.Click+=(s,e)=>{month=month.AddMonths(1);Render();};
        goToday.Click+=(s,e)=>{chosen=today;month=new DateTime(today.Year,today.Month,1);Render();};Render();
        var below=editor.PointToScreen(new Point(0,editor.Height+8));var above=editor.PointToScreen(new Point(0,-8));int y=below.Y+dialog.Height<=work.Bottom?below.Y:above.Y-dialog.Height;
        dialog.Location=new Point(Math.Clamp(below.X,work.Left,Math.Max(work.Left,work.Right-dialog.Width)),Math.Clamp(y,work.Top,Math.Max(work.Top,work.Bottom-dialog.Height)));
        if(dialog.ShowDialog(this)==DialogResult.OK&&chosen>=min&&chosen<=max){editor.Text=chosen.ToString("dd/MM/yyyy",italian);CommitWorkDate(editor,key);}
    }
    void BuildSite(){var page=Page("Dati_Cantiere","Anagrafica del cantiere · * Campo obbligatorio");
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Bg,Padding=new Padding(2,2,14,10)};
        page.Controls.Add(scroll);scroll.BringToFront();
        var groups=new[]{("Dati generali del cantiere",0,5),("Direttore tecnico e capocantiere",5,6),("Committente / RUP",11,5),("Coordinatore per la progettazione/esecuzione (CSP/CSE)",16,10),("Dati economici e tempi",26,6)};
        using var measureFont=UiTheme.Font(12);
        using var titleFont=UiTheme.Font(13,FontStyle.Bold);
        int rowHeight=Math.Max(54,TextRenderer.MeasureText("Ag",measureFont).Height+32);
        int labelHeight=Math.Max(26,TextRenderer.MeasureText("Ag",measureFont).Height+8);
        int slotHeight=rowHeight+labelHeight;
        int titleHeight=Math.Max(50,TextRenderer.MeasureText("Ag",titleFont).Height*2+12);
        int sectionExtra=titleHeight+30;
        int generalLabelWidth=Labels.Take(3).Concat(Labels.Skip(11).Take(5)).Max(x=>TextRenderer.MeasureText(x+" *",measureFont).Width)+30;
        var stack=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=false,ColumnCount=1,RowCount=groups.Length,BackColor=Bg,Padding=Padding.Empty,Margin=Padding.Empty,GrowStyle=TableLayoutPanelGrowStyle.FixedSize};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(stack);
        for(int section=0;section<groups.Length;section++){
            int h=section==0?3*rowHeight+slotHeight:section==2?5*rowHeight:groups[section].Item3*slotHeight;
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute,h+sectionExtra));
        }
        void FitStack(){stack.Height=(int)stack.RowStyles.Cast<RowStyle>().Sum(x=>x.Height);}
        FitStack();
        for(int section=0;section<groups.Length;section++){
            int index=section;var group=groups[index];bool paired=index==1||index==3;bool slots=paired||index==4;
            int rowCount=index==0?4:group.Item3;
            int expandedHeight=(index==0?3*rowHeight+slotHeight:index==2?5*rowHeight:rowCount*slotHeight)+sectionExtra;
            var card=new RoundedPanel{Dock=DockStyle.Fill,Radius=12,Margin=new Padding(3,3,3,10),Padding=new Padding(2),BackColor=Color.White};stack.Controls.Add(card,0,index);
            if(index==0){siteRightCard=card;card.SizeChanged+=(s,e)=>FitLogo();card.LocationChanged+=(s,e)=>FitLogo();}
            var title=new Button{Text="▾   "+group.Item1,Dock=DockStyle.Top,Height=titleHeight,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,BackColor=UiTheme.Selection,ForeColor=Navy,Font=UiTheme.Font(13,FontStyle.Bold),Padding=new Padding(12,0,8,0),TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.Hand};
            title.FlatAppearance.BorderSize=0;title.FlatAppearance.MouseOverBackColor=Color.FromArgb(207,227,235);
            if(index==3){
                // Il checkbox rimane visibile anche quando la sezione è chiusa; non propaga il clic al titolo.
                var header=new TableLayoutPanel{Dock=DockStyle.Top,Height=titleHeight,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=UiTheme.Selection};
                int checkWidth=Math.Max(145,TextRenderer.MeasureText(sameCoordinator.Text,sameCoordinator.Font).Width+62);
                header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,checkWidth));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                title.Dock=DockStyle.Fill;title.Margin=Padding.Empty;header.Controls.Add(title,0,0);
                var checkFrame=new RoundedPanel{Dock=DockStyle.Fill,Radius=7,Margin=new Padding(3,5,8,5),BackColor=Color.White,BorderColor=Color.FromArgb(157,187,199)};
                var checkLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=Color.White};
                checkLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));checkLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));checkLayout.Controls.Add(sameCoordinator,0,0);checkFrame.Controls.Add(checkLayout);header.Controls.Add(checkFrame,1,0);card.Controls.Add(header);
                sameCoordinator.CheckedChanged+=(s,e)=>ChangeCoordinatorLink();
            }else card.Controls.Add(title);
            var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=rowCount,Padding=new Padding(10,5,10,5),BackColor=Color.White,GrowStyle=TableLayoutPanelGrowStyle.FixedSize};
            table.ColumnStyles.Add(new ColumnStyle(slots?SizeType.Percent:SizeType.Absolute,slots?50:generalLabelWidth));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,slots?50:100));
            for(int r=0;r<rowCount;r++)table.RowStyles.Add(new RowStyle(SizeType.Absolute,slots||index==0&&r==3?slotHeight:rowHeight));
            card.Controls.Add(table);table.BringToFront();bool expanded=true;
            title.Click+=(s,e)=>{expanded=!expanded;stack.SuspendLayout();card.SuspendLayout();try{
                table.Visible=expanded;title.Text=(expanded?"▾   ":"▸   ")+group.Item1;stack.RowStyles[index].Height=expanded?expandedHeight:titleHeight+18;FitStack();
            }finally{card.ResumeLayout(true);stack.ResumeLayout(true);}FitLogo();};
            TableLayoutPanel? revisionLine=null;
            if(index==0){
                revisionLine=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
                int dateWidth=Math.Max(160,TextRenderer.MeasureText("31/12/2027",measureFont).Width+82);
                int revisionWidth=Math.Max(100,TextRenderer.MeasureText("Revisione",measureFont).Width+32);
                revisionLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,dateWidth));revisionLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,revisionWidth));revisionLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                revisionLine.RowStyles.Add(new RowStyle(SizeType.Percent,100));table.Controls.Add(revisionLine,0,3);table.SetColumnSpan(revisionLine,2);
            }
            var fieldSlots=new List<TableLayoutPanel>();
            for(int j=0;j<group.Item3+(index==0?1:0);j++){
                int i=index==0&&j==5?PosData.Keys.Length-1:group.Item2+j;string key=PosData.Keys[i];int r=j;
                bool revisionField=index==0&&j>=3;
                var lab=new Label{Text=(key=="REVISIONE"?"Rev.":Labels[i])+(PosValidation.Required.ContainsKey(key)?" *":""),Font=UiTheme.Font(12),AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(6,0,8,0),ForeColor=Navy,UseMnemonic=false};Control control;
                if(key is "NOME_DT" or "NOME_CC"){var cb=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Anchor=AnchorStyles.Left|AnchorStyles.Right,Font=UiTheme.Font(12)};cb.SelectedIndexChanged+=(s,e)=>{if(!loading&&!updatingDynamic)AssignLeader(key.EndsWith("DT")?"DT":"CC",(cb.SelectedItem as PersonChoice)?.Id??"");};control=cb;}
                else{bool readOnly=key is "TEL_DT" or "EMAIL_DT" or "TEL_CC" or "EMAIL_CC";
                    TextBox text=key is "EURO_LAV" or "EURO_SIC"?new MoneyTextBox():DigitsFields.Any(x=>x.Key==key)?new DigitsTextBox():new TextBox();
                    text.Anchor=AnchorStyles.Left|AnchorStyles.Right;text.Font=UiTheme.Font(12);text.ReadOnly=readOnly;text.BackColor=readOnly?Color.FromArgb(237,241,243):Color.White;text.ForeColor=Navy;text.BorderStyle=BorderStyle.None;
                    text.TextChanged+=(s,e)=>{Mark();if(!loading&&(key is "NOME_CANTIERE" or "VIA_CANTIERE" or "CITTA_CANTIERE" or "REVISIONE"))RefreshProjectHeader();if(!loading&&(key is "I_LAV" or "F_LAV"))UpdateDateControls();if(key=="DATA")text.ForeColor=string.IsNullOrWhiteSpace(text.Text)||TryWorkDate(text.Text,out _)?Navy:Color.Firebrick;if(!loading&&coordinatorsLinked&&CoordinatorPairs.Any(x=>x.Csp==key))SyncCoordinator();};control=text;}
                fields[key]=control;fieldLabels[key]=lab;
                revealFields[key]=()=>{if(!expanded)title.PerformClick();scroll.ScrollControlIntoView(control);control.Focus();};
                TableLayoutPanel? slot=null;
                if(revisionField||slots){
                    slot=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,4,0),Padding=Padding.Empty};
                    slot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));slot.RowStyles.Add(new RowStyle(SizeType.Absolute,labelHeight));slot.RowStyles.Add(new RowStyle(SizeType.Percent,100));slot.Controls.Add(lab,0,0);
                    if(revisionField)revisionLine!.Controls.Add(slot,j-3,0);
                    else{table.Controls.Add(slot,0,j);table.SetColumnSpan(slot,2);fieldSlots.Add(slot);}
                }else table.Controls.Add(lab,0,r);
                var fieldFrame=new RoundedPanel{Radius=8,Dock=DockStyle.Fill,Margin=new Padding(4,5,12,5),Padding=new Padding(10,4,10,4),BackColor=control.BackColor,BorderColor=Color.FromArgb(181,197,206)};
                fieldFrames[key]=fieldFrame;
                control.Anchor=AnchorStyles.Top|AnchorStyles.Left;control.Margin=Padding.Empty;
                Button? calendarButton=null;
                if((key is "DATA" or "I_LAV" or "F_LAV")&&control is TextBox dateEditor){
                    calendarButton=new Button{Text="",Image=ToolbarIcon("calendar",Teal),FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Teal,Cursor=Cursors.Hand,AccessibleName="Apri calendario: "+Labels[i],Margin=Padding.Empty};
                    calendarButton.FlatAppearance.BorderSize=0;calendarButton.FlatAppearance.MouseOverBackColor=Bg;
                    var dateIcon=calendarButton.Image;calendarButton.Disposed+=(s,e)=>dateIcon?.Dispose();
                    if(key=="F_LAV")endDateButton=calendarButton;
                    calendarButton.Click+=(s,e)=>ChooseWorkDate(dateEditor,key);
                    dateEditor.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ChooseWorkDate(dateEditor,key);};
                    fieldFrame.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&dateEditor.Enabled)ChooseWorkDate(dateEditor,key);};
                    dateEditor.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.F4||(e.Alt&&e.KeyCode==Keys.Down)){e.Handled=true;e.SuppressKeyPress=true;ChooseWorkDate(dateEditor,key);}};
                    dateEditor.Leave+=(s,e)=>CommitWorkDate(dateEditor,key);
                    fieldFrame.Controls.Add(calendarButton);
                }
                void PlaceField(){int h=control is TextBox tb?tb.PreferredHeight:((ComboBox)control).PreferredHeight;
                    int w=Math.Max(1,fieldFrame.ClientSize.Width-fieldFrame.Padding.Horizontal);
                    if(calendarButton!=null){int bw=34,bh=Math.Max(28,h+4);calendarButton.SetBounds(Math.Max(fieldFrame.Padding.Left,fieldFrame.ClientSize.Width-fieldFrame.Padding.Right-bw),Math.Max(0,(fieldFrame.ClientSize.Height-bh)/2),bw,bh);w=Math.Max(1,w-bw-4);}
                    control.SetBounds(fieldFrame.Padding.Left,Math.Max(0,(fieldFrame.ClientSize.Height-h)/2),w,h);}
                fieldFrame.Controls.Add(control);fieldFrame.SizeChanged+=(s,e)=>PlaceField();control.FontChanged+=(s,e)=>PlaceField();
                if(slot!=null)slot.Controls.Add(fieldFrame,0,1);else table.Controls.Add(fieldFrame,1,r);PlaceField();
            }
            if(slots){
                bool fitting=false;bool? lastWide=null;
                int maxLabel=Labels.Skip(group.Item2).Take(group.Item3).Max(x=>TextRenderer.MeasureText(x+" *",measureFont).Width);
                // Due colonne solo quando entrambe possono mostrare le etichette intere.
                int minSlotWidth=Math.Max(300,maxLabel+48);
                void FitFields(){
                    if(fitting||table.ClientSize.Width<200)return;
                    bool wide=table.ClientSize.Width-table.Padding.Horizontal>=2*minSlotWidth;
                    if(lastWide==wide)return;
                    fitting=true;lastWide=wide;table.SuspendLayout();stack.SuspendLayout();try{
                        int half=fieldSlots.Count/2;
                        // Prima libera le celle, poi riposiziona: nessuna sovrapposizione durante il cambio layout.
                        foreach(var slot in fieldSlots)table.Controls.Remove(slot);
                        for(int j=0;j<fieldSlots.Count;j++){
                            var slot=fieldSlots[j];int r=wide?(paired?j%half:j/2):j;
                            int c=wide?(paired?(j>=half?1:0):j%2):0;
                            table.SetColumnSpan(slot,wide?1:2);table.Controls.Add(slot,c,r);
                        }
                        int rows=wide?half:fieldSlots.Count;
                        for(int r=0;r<rowCount;r++)table.RowStyles[r].Height=r<rows?slotHeight:0;
                        expandedHeight=rows*slotHeight+sectionExtra;
                        if(expanded){stack.RowStyles[index].Height=expandedHeight;FitStack();}
                    }finally{table.ResumeLayout(true);stack.ResumeLayout(true);fitting=false;}
                }
                table.ClientSizeChanged+=(s,e)=>FitFields();FitFields();
            }
        }
    }
    void BuildSubs(){var p=Page("Dati_Sub","Indica il numero di subappaltatori e selezionali dalla rubrica.");
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(4),BackColor=Bg};p.Controls.Add(scroll);scroll.BringToFront();
        using var measureFont=UiTheme.Font(12);subRowHeight=Math.Max(54,TextRenderer.MeasureText("Ag",measureFont).Height+32);
        subHeaderHeight=Math.Max(50,TextRenderer.MeasureText("Ag",measureFont).Height*2+12);
        subCard=new RoundedPanel{Dock=DockStyle.Top,Height=120,Padding=new Padding(2),Radius=12,BackColor=Color.White};scroll.Controls.Add(subCard);
        var subHeading=new Label{Text="Imprese subappaltatrici",Dock=DockStyle.Top,Height=subHeaderHeight,BackColor=UiTheme.Selection,ForeColor=Navy,Font=UiTheme.Font(13,FontStyle.Bold),Padding=new Padding(12,0,8,0),TextAlign=ContentAlignment.MiddleLeft};subCard.Controls.Add(subHeading);
        var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=PosData.MaxSubs+1,BackColor=Color.White,Padding=new Padding(10,5,10,5)};subTable=t;
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Math.Max(TextRenderer.MeasureText("Numero imprese",measureFont).Width,TextRenderer.MeasureText("Subappaltatore 9",measureFont).Width)+30));t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));subCard.Controls.Add(t);t.BringToFront();
        t.RowStyles.Add(new RowStyle(SizeType.Absolute,subRowHeight));t.Controls.Add(new Label{Text="Numero imprese",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy,Font=UiTheme.Font(12),Margin=new Padding(6,0,8,0)},0,0);
        count.Font=new Font("Segoe UI",12);
        count.Items.AddRange(Enumerable.Range(0,PosData.MaxSubs+1).Select(i=>(object)i.ToString()).ToArray());count.SelectedIndex=0;count.Anchor=AnchorStyles.Left;t.Controls.Add(count,1,0);
        for(int i=0;i<PosData.MaxSubs;i++){t.RowStyles.Add(new RowStyle(SizeType.Absolute,0));var label=new Label{Text=$"Subappaltatore {i+1}",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy,Font=UiTheme.Font(12),Margin=new Padding(6,0,8,0)};subLabels[i]=label;t.Controls.Add(label,0,i+1);var cb=new ComboBox{DropDownStyle=ComboBoxStyle.DropDown,Anchor=AnchorStyles.Left|AnchorStyles.Right,Margin=new Padding(3,6,3,6),Font=new Font("Segoe UI",12)};cb.TextChanged+=(s,e)=>{Mark();if(!loading)RefreshSubCounter();var company=model.SubDirectory.FirstOrDefault(x=>PosData.Cell(x,0).Equals(cb.Text,StringComparison.OrdinalIgnoreCase));hints.SetToolTip(cb,company==null?"Seleziona un’impresa dalla rubrica":string.Join("\n",new[]{PosData.Cell(company,1)+" "+PosData.Cell(company,2),PosData.Cell(company,3),PosData.Cell(company,4)}));};subs[i]=cb;t.Controls.Add(cb,1,i+1);}
        count.SelectedIndexChanged+=(s,e)=>{EnableSubs();Mark();if(!loading)RefreshSubCounter();};EnableSubs();
        var tools=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Height=Math.Max(56,Font.Height+32),BackColor=Bg,Margin=Padding.Empty};
        AddButton(tools,"Apri rubrica",()=>ShowPage("Rubrica_SUB"),icon:"book",height:44);p.Controls.Add(tools);tools.SendToBack();scroll.BringToFront();
    }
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
        g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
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
        var header=page.Controls.OfType<Label>().First();header.Text="Seleziona e ordina le schede. Doppio clic sul file per cambiarlo; sul titolo per modificarlo.";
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
            body.Controls.Add(new Label{Text="Titolo scheda",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy},0,2);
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
        var toolbarNames=toolbar.Controls.Cast<RoundedButton>().Select(b=>b.Text).ToArray();bool fittingTools=false;void FitTools(){if(fittingTools||toolsRow.ClientSize.Width<200)return;fittingTools=true;toolsRow.SuspendLayout();try{var buttons=toolbar.Controls.Cast<RoundedButton>().ToArray();int commandWidth=buttons.Select((b,i)=>TextRenderer.MeasureText(toolbarNames[i],b.Font).Width+48).Sum();bool narrow=commandWidth>toolsRow.ClientSize.Width-10;for(int i=0;i<buttons.Length;i++){var b=buttons[i];b.Text=narrow?toolbarNames[i] switch{"Seleziona tutti"=>"Tutti","Deseleziona tutti"=>"Nessuno","Aggiungi lavoratore"=>"Aggiungi","Aggiungi subappaltatore"=>"Aggiungi","Aggiungi mansione"=>"Aggiungi",_=>toolbarNames[i]}:toolbarNames[i];hints.SetToolTip(b,toolbarNames[i]);b.Width=Math.Min(Math.Max(1,toolsRow.ClientSize.Width/Math.Max(1,buttons.Length)-10),TextRenderer.MeasureText(b.Text,b.Font).Width+40);}commandWidth=buttons.Sum(b=>b.Width+b.Margin.Horizontal);int capWidth=TextRenderer.MeasureText(header.Text,header.Font).Width+12;bool wrap=commandWidth+capWidth>toolsRow.ClientSize.Width;toolsRow.RowCount=2;if(toolsRow.RowStyles.Count<2)toolsRow.RowStyles.Add(new RowStyle(SizeType.Absolute,0));toolsRow.SetColumnSpan(header,1);toolsRow.SetColumnSpan(toolbar,1);toolsRow.SetCellPosition(header,new TableLayoutPanelCellPosition(0,0));toolsRow.SetCellPosition(toolbar,new TableLayoutPanelCellPosition(wrap?0:1,wrap?1:0));if(wrap){toolsRow.SetColumnSpan(header,2);toolsRow.SetColumnSpan(toolbar,2);}int bh=Math.Max(46,Font.Height+20);int hh=Math.Max(36,header.Font.Height+12);toolsRow.RowStyles[0].SizeType=SizeType.Absolute;toolsRow.RowStyles[0].Height=wrap?hh:bh+10;toolsRow.RowStyles[1].SizeType=SizeType.Absolute;toolsRow.RowStyles[1].Height=wrap?bh+10:0;toolsRow.Height=(int)(toolsRow.RowStyles[0].Height+toolsRow.RowStyles[1].Height);foreach(var b in buttons)b.Height=bh;}finally{toolsRow.ResumeLayout(true);fittingTools=false;}}toolsRow.SizeChanged+=(s,e)=>FitTools();FitTools();
        if(name=="Dati_Chimici"){var searchBar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=Math.Max(48,Font.Height+22),WrapContents=false,Padding=new Padding(0,4,0,4),Margin=Padding.Empty};var filter=new TextBox{Width=280,PlaceholderText="Cerca sostanza o produttore…",Font=UiTheme.Font(12)};var only=new CheckBox{Text="Solo selezionati",AutoSize=true,Margin=new Padding(12,6,0,0),ForeColor=Navy};searchBar.Controls.Add(filter);searchBar.Controls.Add(only);page.Controls.Add(searchBar);searchBar.SendToBack();void Filter(){if(IsDisposed||g.IsDisposed||!g.EndEdit())return;g.CurrentCell=null;foreach(DataGridViewRow row in g.Rows){row.Visible=IsDraft(row)||((!only.Checked||Checked(row,3))&&Enumerable.Range(0,3).Any(i=>CellText(row,i).Contains(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)));}}refreshChemicalFilter=Filter;filter.TextChanged+=(s,e)=>Filter();only.CheckedChanged+=(s,e)=>Filter();g.CellValueChanged+=(s,e)=>{if(!loading&&!updatingDynamic&&only.Checked&&e.RowIndex>=0&&e.ColumnIndex==3)BeginInvoke(new Action(Filter));};g.RowsAdded+=(s,e)=>{if(!loading&&only.Checked)BeginInvoke(new Action(Filter));};}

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
    void BulkSelect(string name,bool value){var g=grids[name];if(!g.EndEdit())return;CompactDynamic(name);bool old=updatingDynamic;updatingDynamic=true;g.SuspendLayout();try{foreach(DataGridViewRow row in g.Rows){if(IsDraft(row)||!HasName(row))continue;if(name=="Dati_Lavoratori"){if(!value||WorkerGroup(CellText(row,1)).Length==0)row.Cells[2].Value=value;}else row.Cells[3].Value=value;}if(name=="Dati_Lavoratori")SyncLeaders();}finally{g.ResumeLayout(true);updatingDynamic=old;}if(name=="Dati_Lavoratori"&&workerHelp!=null)workerHelp.Text=value?"Selezionati i tecnici; DT e capocantiere invariati.":"Seleziona i lavoratori presenti in cantiere.";MarkGrid(name);if(name=="Dati_Chimici")refreshChemicalFilter?.Invoke();}
    List<string> WorkerIssues(){var result=new List<string>();var present=model.Workers.Where(w=>PosData.Yes(PosData.Cell(w,2))).ToList();foreach(var group in new[]{"DT","CC"})if(present.Count(w=>WorkerGroup(PosData.Cell(w,1))==group)>1)result.Add(group=="DT"?"Seleziona un solo direttore tecnico di cantiere nel tab Lavoratori.":"Seleziona un solo capocantiere nel tab Lavoratori (anche se addetto alle emergenze).");foreach(var w in present){if(!WorkerRoles.Contains(PosData.Cell(w,1),StringComparer.OrdinalIgnoreCase))result.Add("Verifica la mansione di "+PosData.Cell(w,0)+" nel tab Lavoratori.");if(!model.Personnel.Any(p=>PosData.Cell(p,3)==PosData.Cell(w,4)))result.Add("Anagrafica personale mancante: "+PosData.Cell(w,0));}return result;}
    sealed record PersonChoice(string Id,string Display){public override string ToString()=>Display;}
    void UpdateContact(string suffix){var id=((ComboBox)fields["NOME_"+suffix]).SelectedItem is PersonChoice choice?choice.Id:"";var r=model.Personnel.FirstOrDefault(x=>PosData.Cell(x,3)==id);fields["TEL_"+suffix].Text=r==null?"":PosData.Cell(r,1);fields["EMAIL_"+suffix].Text=r==null?"":PosData.Cell(r,2);}
    void SyncLeaders(){if(!grids.TryGetValue("Dati_Lavoratori",out var g))return;bool old=updatingDynamic;updatingDynamic=true;try{foreach(var key in new[]{"DT","CC"}){var matches=g.Rows.Cast<DataGridViewRow>().Where(w=>Checked(w,2)&&WorkerGroup(CellText(w,1))==key).ToList();var cb=(ComboBox)fields["NOME_"+key];string id=matches.Count==1?Convert.ToString(matches[0].Tag)??"":"";cb.SelectedIndex=Math.Max(0,cb.Items.Cast<PersonChoice>().ToList().FindIndex(x=>x.Id==id));UpdateContact(key);}}finally{updatingDynamic=old;}}
    void AssignLeader(string group,string id){var g=grids["Dati_Lavoratori"];if(!g.EndEdit())return;bool old=updatingDynamic;updatingDynamic=true;try{
        var selected=g.Rows.Cast<DataGridViewRow>().FirstOrDefault(w=>id.Length>0&&Equals(w.Tag,id));
        foreach(DataGridViewRow w in g.Rows){if(w==selected)continue;if(WorkerGroup(CellText(w,1))==group&&Checked(w,2))w.Cells[2].Value=false;}
        if(selected!=null){selected.Cells[1].Value=PersonnelRules.Role(group,Checked(selected,3));selected.Cells[2].Value=true;}
        SyncLeaders();
    }finally{updatingDynamic=old;}MarkGrid("Dati_Lavoratori");}
    void EnableSubs(){if(subTable==null||subCard==null)return;subTable.SuspendLayout();for(int i=0;i<PosData.MaxSubs;i++){bool visible=i<SubCount;subTable.RowStyles[i+1].Height=visible?subRowHeight:0;subs[i].Visible=visible;subLabels[i].Visible=visible;}subCard.Height=subRowHeight*(SubCount+1)+subHeaderHeight+subCard.Padding.Vertical+subTable.Padding.Vertical+4;subTable.ResumeLayout(true);}
    void Mark(){if(!loading){validationPending=true;dirty=true;lastEdit=Environment.TickCount64;status.Text="Modifiche da salvare…";}}
    void MarkGrid(string name){if(!loading){if(IsRubric(name))changedRubrics.Add(name);else RefreshGridCounter(name);}Mark();}
    void LoadGrid(string name,List<string[]> rows){var g=grids[name];g.Rows.Clear();
        if(name=="Dati_Lavoratori"&&g.Columns[1] is DataGridViewComboBoxColumn roles){roles.Items.Clear();roles.Items.AddRange(PersonnelRules.Options(catalog,rows.Select(w=>PosData.Cell(w,1))).Cast<object>().ToArray());}
        if(name=="Schede"){
            foreach(var row in rows.Where(x=>PosData.Cell(x,1).Trim().Length>0).OrderBy(x=>PosData.Number(PosData.Cell(x,2)))){
                int index=g.Rows.Add(PosData.Yes(PosData.Cell(row,0)),PosData.Cell(row,1),PosData.Cell(row,2),PosData.Cell(row,3));g.Rows[index].Cells[4].ToolTipText="Rimuovi scheda dall’elenco";
            }
            EnsureJobDraft(g);RenumberJobs(g);if(g.Rows.Count>1)SelectJobRow(g,g.Rows[0]);fitJobColumns?.Invoke();return;
        }
        foreach(var row in rows){
        int columns=DynamicGrid(name)?DataColumns(name):g.Columns.Count;object[] values=Enumerable.Range(0,columns).Select(i=>g.Columns[i] is DataGridViewCheckBoxColumn?(object)PosData.Yes(PosData.Cell(row,i)):(name=="Dati_Chimici"&&i<2?PosData.Cell(row,i).ToUpperInvariant():PosData.Cell(row,i))).ToArray();
        if(DynamicGrid(name)&&Enumerable.Range(0,name=="Dati_Chimici"?3:columns).All(i=>string.IsNullOrWhiteSpace(PosData.Cell(row,i))))continue;
        if(name=="Dati_Lavoratori"){
            int index=g.Rows.Add();var gridRow=g.Rows[index];var role=(DataGridViewComboBoxCell)gridRow.Cells[1];string raw=PosData.Cell(row,1).Trim();string canonical=WorkerRoles.FirstOrDefault(x=>x.Equals(raw,StringComparison.OrdinalIgnoreCase))??raw;if(canonical.Length>0&&!role.Items.Contains(canonical))role.Items.Add(canonical);gridRow.Cells[0].Value=values[0];role.Value=canonical.Length>0?canonical:WorkerRoles[4];gridRow.Cells[2].Value=values[2];gridRow.Tag=PosData.Cell(row,4);var person=model.Personnel.FirstOrDefault(x=>PosData.Cell(x,3)==PosData.Cell(row,4));if(person!=null)gridRow.Cells[0].ToolTipText=PosData.Cell(person,1)+"  "+PosData.Cell(person,2);UpdateDynamicRow(name,gridRow,-1);
        }else{int index=g.Rows.Add(values);if(DynamicGrid(name)){var gridRow=g.Rows[index];if(name=="Rubrica_PERSONALE")gridRow.Tag=PosData.Cell(row,3);UpdateDynamicRow(name,gridRow,-1);gridRow.Cells[columns].ToolTipText="Elimina dall'archivio";}}
    }if(DynamicGrid(name))EnsureDraft(name);if(name=="Dati_Lavoratori"){int width=WorkerRoles.Max(x=>TextRenderer.MeasureText(x,g.Font).Width)+Math.Max(44,SystemInformation.VerticalScrollBarWidth+26);g.Columns[1].MinimumWidth=width;g.Columns[1].Width=Math.Max(width,g.Columns[1].Width);if(g.Columns[1] is DataGridViewComboBoxColumn combo)combo.DropDownWidth=width;int names=rows.Select(x=>TextRenderer.MeasureText(PosData.Cell(x,0),g.Font).Width+30).DefaultIfEmpty(180).Max();g.Columns[0].MinimumWidth=Math.Max(180,names);}}
    void Choices(ComboBox cb,IEnumerable<string> names){
        var options=names.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(cb.Items.Cast<object>().Select(x=>Convert.ToString(x)??"").SequenceEqual(options,StringComparer.Ordinal))return;
        var text=cb.Text;cb.BeginUpdate();try{cb.Items.Clear();cb.Items.AddRange(options.Cast<object>().ToArray());cb.Text=text;}finally{cb.EndUpdate();}
    }
    void RefreshChoices(){bool old=loading;loading=true;try{var names=new List<PersonChoice>{new("","")};foreach(var person in model.Personnel){string name=PosData.Cell(person,0),id=PosData.Cell(person,3);if(id.Length==0)continue;bool duplicate=model.Personnel.Count(x=>PosData.Cell(x,0).Equals(name,StringComparison.OrdinalIgnoreCase))>1;names.Add(new(id,duplicate?name+" ["+(PosData.Cell(person,2).Length>0?PosData.Cell(person,2):id.Substring(0,Math.Min(6,id.Length)))+"]":name));}foreach(var key in new[]{"DT","CC"}){var cb=(ComboBox)fields["NOME_"+key];cb.Items.Clear();cb.Items.AddRange(names.Cast<object>().ToArray());cb.SelectedIndex=0;}foreach(var cb in subs)Choices(cb,model.SubDirectory.Select(x=>x[0]));SyncLeaders();}finally{loading=old;}}
    void SyncRubricChoices(){
        if(changedRubrics.Count==0)return;bool old=loading;loading=true;
        try{
            if(changedRubrics.Contains("Rubrica_PERSONALE")){
                CompactDynamic("Rubrica_PERSONALE");var next=Rows("Rubrica_PERSONALE",0);
                if(next.Any(x=>string.IsNullOrWhiteSpace(x[0])))throw new InvalidOperationException("Completa il nominativo nella rubrica Personale aziendale.");
                if(next.GroupBy(x=>x[3],StringComparer.Ordinal).Any(x=>x.Count()>1))throw new InvalidOperationException("Identificativo personale duplicato.");
                if(next.GroupBy(x=>x[0]+"|"+x[1]+"|"+x[2],StringComparer.OrdinalIgnoreCase).Any(x=>x.Count()>1))throw new InvalidOperationException("Due nominativi hanno gli stessi dati: verifica la rubrica e distingui eventuali omonimie mediante i recapiti.");
                model.Workers=Rows("Dati_Lavoratori",0);
                foreach(var prev in catalog.Personnel){string id=PosData.Cell(prev,3);var person=next.FirstOrDefault(x=>x[3]==id);if(person==null){if(model.Workers.Any(w=>w[4]==id&&PosData.Yes(w[2])))throw new InvalidOperationException("Deseleziona prima il lavoratore "+prev[0]+" nel cantiere corrente.");model.Workers.RemoveAll(w=>w[4]==id);model.Personnel.RemoveAll(x=>x[3]==id);}else if(!person.SequenceEqual(prev)){model.Personnel.RemoveAll(x=>x[3]==id);model.Personnel.Add((string[])person.Clone());foreach(var w in model.Workers.Where(w=>w[4]==id))w[0]=person[0];}}
                catalog.Personnel=next.Select(x=>(string[])x.Clone()).ToList();PersonnelRules.MergeWorkers(model,catalog.Personnel);LoadGrid("Dati_Lavoratori",model.Workers);RefreshChoices();catalog.Save(PosCatalog.PathFor(layout));
            }
            if(changedRubrics.Contains("Rubrica_SUB")){CompactDynamic("Rubrica_SUB");model.SubDirectory=Rows("Rubrica_SUB",0);foreach(var cb in subs)Choices(cb,model.SubDirectory.Select(x=>x[0]));}
            changedRubrics.Clear();
        }finally{loading=old;}RefreshAllCounters();
    }
    void Populate(){loading=true;validationAttempted=false;foreach(var lab in fieldLabels.Values)lab.ForeColor=Navy;foreach(var frame in fieldFrames.Values){frame.BorderColor=Color.FromArgb(181,197,206);frame.Invalidate();}PersonnelRules.EnsureRoles(catalog);RefreshRoleGrid();PersonnelRules.Migrate(model);PersonnelRules.MergeWorkers(model,catalog.Personnel);ApplyCoordinatorLink(false);if(workerHelp!=null)workerHelp.Text="Seleziona i lavoratori presenti in cantiere.";LoadGrid("Dati_Lavoratori",model.Workers);LoadGrid("Dati_Chimici",model.Chemicals);LoadGrid("Schede",model.Jobs);LoadGrid("Rubrica_PERSONALE",catalog.Personnel);LoadGrid("Rubrica_SUB",model.SubDirectory);foreach(var key in PosData.Keys){if(key is "NOME_DT" or "NOME_CC")continue;if(fields[key] is MoneyTextBox money)money.LoadAmount(model.Get(key));else if((key is "DATA" or "I_LAV" or "F_LAV")&&TryWorkDate(model.Get(key),out var date))fields[key].Text=date.ToString("dd/MM/yyyy",Italian);else fields[key].Text=model.Get(key);}ApplyCoordinatorLink(model.CspEqualsCse);committedStart=fields["I_LAV"].Text;UpdateDateControls();count.SelectedIndex=Math.Clamp(model.SubCount,0,PosData.MaxSubs);for(int i=0;i<PosData.MaxSubs;i++)subs[i].Text=model.Subs.ElementAtOrDefault(i)??"";RefreshChoices();EnableSubs();changedRubrics.Clear();loading=false;dirty=false;refreshChemicalFilter?.Invoke();descriptionEditor?.RefreshData();RefreshAllCounters();RefreshValidationIndicators();}
    List<string[]> Rows(string name,int required){var g=grids[name];var list=new List<string[]>();foreach(DataGridViewRow row in g.Rows){if(row.IsNewRow||(name=="Schede"&&IsDraft(row)))continue;int columns=name=="Schede"?4:DynamicGrid(name)?DataColumns(name):g.Columns.Count;var cells=Enumerable.Range(0,columns).Select(i=>row.Cells[i] is DataGridViewCheckBoxCell?(Checked(row,i)?"1":"0"):CellText(row,i)).ToArray();if(DynamicGrid(name)){if(!HasData(name,row))continue;if(name=="Dati_Chimici"&&(IsDraft(row)||!HasName(row)))cells[3]="0";if(name=="Rubrica_PERSONALE"){if(IsDraft(row))throw new InvalidOperationException("Completa e aggiungi il lavoratore nella rubrica.");cells=cells.Append(Convert.ToString(row.Tag)??"").ToArray();}list.Add(cells);}else if(!string.IsNullOrWhiteSpace(cells[required])){if(name=="Dati_Lavoratori")cells=cells.Append(Convert.ToString(row.Tag)??"").ToArray();list.Add(cells);}}return list;}
    void Snapshot(){foreach(var g in grids.Values)if(!g.EndEdit())throw new InvalidOperationException("Completa la modifica della cella prima del salvataggio.");SyncRubricChoices();SyncCoordinator();model.CspEqualsCse=coordinatorsLinked;foreach(var key in PosData.Keys)model.Fields[key]=fields[key].Text;model.SubCount=SubCount;model.Subs=subs.Select(x=>x.Text.Trim()).ToArray();model.Workers=Rows("Dati_Lavoratori",0);model.Chemicals=Rows("Dati_Chimici",0);foreach(var row in model.Chemicals){row[0]=row[0].ToUpperInvariant();row[1]=row[1].ToUpperInvariant();}model.Jobs=Rows("Schede",1);model.SubDirectory=Rows("Rubrica_SUB",0);model.CustomRoles=PersonnelRules.Options(catalog,model.Workers.Select(w=>PosData.Cell(w,1))).Select(PersonnelRules.BaseRole).Distinct(StringComparer.OrdinalIgnoreCase).Where(x=>!new[]{PersonnelRules.Roles[0],PersonnelRules.Roles[2],PersonnelRules.Roles[4]}.Contains(x,StringComparer.OrdinalIgnoreCase)).ToList();model.Lookup();}
    bool Save(bool show){try{Snapshot();if(PosCatalog.ApplyEdits(catalog,model,catalogBaseline)||!File.Exists(PosCatalog.PathFor(layout))||catalogMigrationPending){catalog.Save(PosCatalog.PathFor(layout));catalogMigrationPending=false;}catalogBaseline=model.CatalogBaseline();model.Save(layout.State);dirty=false;status.Text="Ultimo salvataggio: "+DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");return true;}catch(Exception ex){status.Text="Salvataggio non riuscito: "+ex.Message;if(show)Error(ex.Message);return false;}}
    void Import(){using var d=new OpenFileDialog{Filter="Excel con macro (*.xlsm)|*.xlsm|Excel (*.xlsx)|*.xlsx",Title="Seleziona il tuo Generatore_POS.xlsm",InitialDirectory=layout.Root};if(d.ShowDialog()!=DialogResult.OK)return;if(MessageBox.Show("Importare tutti gli otto fogli? I dati dell'applicazione saranno sostituiti; il file Excel originale non verrà modificato.","Importa Excel",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;var imported=ExcelImport.Read(d.FileName);if(!Save(true))return;if(File.Exists(layout.State))File.Copy(layout.State,layout.State+".bak",true);model=imported;var priorRoles=PersonnelRules.BaseRoles(catalog);catalog=PosCatalog.From(imported);foreach(var role in priorRoles.Skip(3))if(!catalog.CustomRoles!.Contains(role,StringComparer.OrdinalIgnoreCase))catalog.CustomRoles!.Add(role);catalog.Save(PosCatalog.PathFor(layout));catalogBaseline=imported.CatalogBaseline();Populate();Save(true);var issues=WorkerIssues();issues.AddRange(DateAmountIssues());issues.AddRange(model.MigrationNotes);MessageBox.Show("Importazione completata. Verifica le selezioni prima di generare."+(issues.Count>0?"\n\n"+string.Join("\n",issues):""),"Myrtha POS");}
    void Reset(){if(MessageBox.Show("Avviare un nuovo cantiere? I dati anagrafici saranno azzerati. Le selezioni ancora presenti nelle rubriche generali resteranno disponibili; i POS già archiviati non verranno modificati.","Nuovo POS",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;if(!Save(true))return;
        if(File.Exists(layout.State))File.Copy(layout.State,layout.State+".prima-reset.bak",true);
        var next=PosCatalog.ForNew(model,catalog);model=next;catalogBaseline=next.CatalogBaseline();Populate();Mark();Save(true);ShowPage("Dati_Cantiere");}
    void ShowArchive(){
        if(!Save(true))return;
        var projects=PosArchive.Scan(layout);
        using var dialog=new Form{AutoScaleMode=AutoScaleMode.None,Text="MyrthaPOS | Archivio POS",StartPosition=FormStartPosition.CenterParent,Size=new Size(Math.Min(1180,Screen.FromControl(this).WorkingArea.Width-20),Math.Min(800,Screen.FromControl(this).WorkingArea.Height-20)),MinimumSize=new Size(Math.Min(800,Screen.FromControl(this).WorkingArea.Width-20),Math.Min(620,Screen.FromControl(this).WorkingArea.Height-20)),BackColor=Bg,Font=Font,ShowInTaskbar=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(14)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var style in new[]{new RowStyle(SizeType.Absolute,Math.Max(54,Font.Height+26)),new RowStyle(SizeType.Absolute,Math.Max(44,Font.Height+14)),new RowStyle(SizeType.Percent,42),new RowStyle(SizeType.Absolute,0),new RowStyle(SizeType.Percent,58),new RowStyle(SizeType.Absolute,116),new RowStyle(SizeType.Absolute,62)})body.RowStyles.Add(style);dialog.Controls.Add(body);
        var archiveHeader=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty,BackColor=Bg};archiveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));archiveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Math.Max(160,TextRenderer.MeasureText("Cantieri archiviati",Font).Width+30)));archiveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Math.Max(160,TextRenderer.MeasureText("POS generati",Font).Width+30)));archiveHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));archiveHeader.Controls.Add(new Label{Text="Archivio POS",Dock=DockStyle.Fill,Font=UiTheme.Font(18,FontStyle.Bold),ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft},0,0);
        void ArchiveMetric(string label,int value,int col){var card=new RoundedPanel{Dock=DockStyle.Fill,Radius=10,BackColor=Color.White,Margin=new Padding(4),Padding=new Padding(10,4,10,4)};var stack=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty};stack.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(24,Font.Height+4)));stack.RowStyles.Add(new RowStyle(SizeType.Percent,100));stack.Controls.Add(new Label{Text=label,Dock=DockStyle.Fill,Font=UiTheme.Font(10),ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},0,0);stack.Controls.Add(new Label{Text=value.ToString(),Dock=DockStyle.Fill,Font=UiTheme.Font(18,FontStyle.Bold),ForeColor=Teal,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},0,1);card.Controls.Add(stack);archiveHeader.Controls.Add(card,col,0);}
        ArchiveMetric("Cantieri archiviati",projects.Count,1);ArchiveMetric("POS generati",projects.Sum(p=>p.Project.Revisions.Count),2);body.Controls.Add(archiveHeader,0,0);body.RowStyles[0].Height=Math.Max(88,Font.Height*3+18);
        var search=new TextBox{Dock=DockStyle.Fill,PlaceholderText="Cerca per nome, indirizzo o numero cantiere...",Font=UiTheme.Font(12)};body.Controls.Add(search,0,1);
        DataGridView Grid(string[] headers){var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White,EnableHeadersVisualStyles=false,RowTemplate={Height=40}};UiTheme.StyleGrid(grid);grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;foreach(var h in headers)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=h,SortMode=DataGridViewColumnSortMode.NotSortable});return grid;}
        var list=Grid(new[]{"N.","Cantiere","Indirizzo","Ultima rev.","Data"});list.Columns[0].AutoSizeMode=DataGridViewAutoSizeColumnMode.None;list.Columns[0].Width=55;list.Columns[1].FillWeight=150;list.Columns[2].FillWeight=180;list.Columns[3].FillWeight=65;list.Columns[4].MinimumWidth=110;
        var detail=new Label{Dock=DockStyle.Fill,Font=new Font("Segoe UI",12,FontStyle.Bold),ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        var history=Grid(new[]{"Revisione","Data","Descrizione"});history.Columns[0].MinimumWidth=112;history.Columns[1].MinimumWidth=120;history.Columns[0].FillWeight=40;history.Columns[1].FillWeight=55;history.Columns[2].FillWeight=200;var split=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,SplitterWidth=8,BackColor=Bg,Panel1MinSize=25,Panel2MinSize=25,Margin=Padding.Empty};split.Panel1.Controls.Add(list);detail.Dock=DockStyle.Top;detail.Height=Math.Max(46,detail.Font.Height+20);split.Panel2.Controls.Add(history);split.Panel2.Controls.Add(detail);detail.SendToBack();history.BringToFront();body.Controls.Add(split,0,2);body.SetRowSpan(split,3);
        string archiveWindow=Path.Combine(Path.GetDirectoryName(layout.State)!,"finestra_archivio.txt");double ratio=.45;
        try{if(File.Exists(archiveWindow)){var parts=File.ReadAllText(archiveWindow).Split(';');if(parts.Length==4&&int.TryParse(parts[0],out int aw)&&int.TryParse(parts[1],out int ah)){var work=Screen.FromControl(this).WorkingArea;dialog.Size=new Size(Math.Clamp(aw,dialog.MinimumSize.Width,Math.Max(dialog.MinimumSize.Width,work.Width-20)),Math.Clamp(ah,dialog.MinimumSize.Height,Math.Max(dialog.MinimumSize.Height,work.Height-20)));if(parts[2]=="1")dialog.WindowState=FormWindowState.Maximized;if(double.TryParse(parts[3],NumberStyles.Float,CultureInfo.InvariantCulture,out double f))ratio=Math.Clamp(f,.15,.85);}}}catch(IOException){}catch(UnauthorizedAccessException){}
        dialog.Shown+=(s,e)=>{if(split.Height>split.Panel1MinSize+split.Panel2MinSize+split.SplitterWidth)split.SplitterDistance=Math.Clamp((int)(split.Height*ratio),split.Panel1MinSize,split.Height-split.Panel2MinSize-split.SplitterWidth);};
        dialog.FormClosed+=(s,e)=>{try{var b=dialog.WindowState==FormWindowState.Normal?dialog.Bounds:dialog.RestoreBounds;File.WriteAllText(archiveWindow,string.Join(";",b.Width,b.Height,dialog.WindowState==FormWindowState.Maximized?1:0,(split.Height>0?(double)split.SplitterDistance/split.Height:ratio).ToString(CultureInfo.InvariantCulture)));}catch(IOException){}catch(UnauthorizedAccessException){}};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};body.Controls.Add(actions,0,5);
        var other=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};body.Controls.Add(other,0,6);
        ArchivedProject? SelectedProject()=>list.SelectedRows.Count==0?null:list.SelectedRows[0].Tag as ArchivedProject;
        PosRevision? SelectedRevision()=>history.SelectedRows.Count==0?null:history.SelectedRows[0].Tag as PosRevision;
        void OpenWord(ArchivedProject p,PosRevision r){string path=PosArchive.FileIn(p.Folder,r.WordFile);if(!File.Exists(path))throw new FileNotFoundException("Documento Word non trovato.",path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        void LoadRevision(ArchivedProject p,PosRevision r){
            if(MessageBox.Show(dialog,"Caricare i dati della rev. "+r.Display+" di "+p.Project.Name+"? La bozza corrente sarà sostituita (ne verrà conservata una copia in Dati).","Carica revisione",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(p.Project.Revisions.Max(x=>x.Number)>=999999)throw new InvalidOperationException("Numero massimo di revisione raggiunto.");
            var next=PosCatalog.ForRevision(PosArchive.ReadData(p,r),catalog);
            next.ProjectId=p.Project.Id;next.BaseRevision=r.Number;next.Fields["REVISIONE"]=(p.Project.Revisions.Max(x=>x.Number)+1).ToString("D2");next.Fields["DATA"]=(TryWorkDate(p.Project.Revisions.Last().Date,out var lastDate)&&lastDate>DateTime.Today?lastDate:DateTime.Today).ToString("dd/MM/yyyy");next.Fields["REV_DESC"]="";
            if(File.Exists(layout.State))File.Copy(layout.State,layout.State+".prima-revisione.bak",true);
            model=next;catalogBaseline=next.CatalogBaseline();Populate();Mark();Save(true);ShowPage("Dati_Cantiere");dialog.Close();if(model.MigrationNotes.Count>0)MessageBox.Show(this,string.Join("\n",model.MigrationNotes),"Verifica dati storici",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        var openLatest=AddButton(actions,"Apri ultimo Word",()=>{var p=SelectedProject();if(p!=null)OpenWord(p,p.Project.Revisions.Last());},icon:"word",height:42);
        var newRev=AddButton(actions,"Crea nuova revisione",()=>{var p=SelectedProject();if(p!=null)LoadRevision(p,p.Project.Revisions.Last());},true,icon:"word",height:42);
        var openOld=AddButton(actions,"Word selezionato",()=>{var p=SelectedProject();var r=SelectedRevision();if(p!=null&&r!=null)OpenWord(p,r);},height:42);
        var loadOld=AddButton(actions,"Carica dati",()=>{var p=SelectedProject();var r=SelectedRevision();if(p!=null&&r!=null)LoadRevision(p,r);},height:42);
        var openFolder=AddButton(other,"Cartella cantiere",()=>{var p=SelectedProject();if(p!=null)OpenFolder(p.Folder);},icon:"folder",height:36);
        AddButton(other,"Apri POS_generati",()=>OpenFolder(layout.Output),icon:"folder",height:36);AddButton(other,"Chiudi",()=>dialog.Close(),height:36);
        void FitActions(){int available=Math.Max(1,body.ClientSize.Width-body.Padding.Horizontal-12);foreach(var panel in new[]{actions,other}){int n=panel.Controls.Count;int desired=panel.Controls.Cast<Control>().Max(c=>TextRenderer.MeasureText(c.Text,c.Font).Width+62);int cols=panel==actions?(available>=4*desired?4:2):(available>=3*desired?3:2);int width=Math.Max(1,available/cols-10);foreach(Control c in panel.Controls){c.Width=width;c.Height=Math.Max(48,c.Font.Height+20);if(c is RoundedButton rb)rb.CompactToolbar=width<desired;}int rows=(n+cols-1)/cols;body.RowStyles[panel==actions?5:6].Height=rows*(panel.Controls.Cast<Control>().Max(c=>c.Height)+8)+8;}}dialog.Resize+=(s,e)=>FitActions();dialog.Shown+=(s,e)=>FitActions();FitActions();
        void Buttons(){bool has=SelectedProject()!=null,rev=SelectedRevision()!=null;openLatest.Enabled=newRev.Enabled=openFolder.Enabled=has;openOld.Enabled=loadOld.Enabled=has&&rev;var r=SelectedRevision();openOld.Text=r==null?"Word selezionato":"Word rev. "+r.Display;loadOld.Text=r==null?"Carica dati":"Carica dati rev. "+r.Display;}
        void History(){history.Rows.Clear();var p=SelectedProject();detail.Text=p==null?"Nessun cantiere selezionato":p.Project.Name+"  |  Storico delle revisioni";if(p!=null)foreach(var r in p.Project.Revisions.OrderByDescending(x=>x.Number)){int i=history.Rows.Add("Rev. "+r.Display,r.Date,r.Description);history.Rows[i].Tag=r;}if(history.Rows.Count>0)history.Rows[0].Selected=true;Buttons();}
        void Filter(){list.Rows.Clear();string q=search.Text.Trim();foreach(var p in projects.Where(x=>(x.Project.Index.ToString("D2")+" "+x.Project.Name+" "+x.Project.Address).Contains(q,StringComparison.OrdinalIgnoreCase))){var latest=p.Project.Revisions.Last();int i=list.Rows.Add(p.Project.Index.ToString("D2"),p.Project.Name,p.Project.Address,latest.Display,latest.Date);list.Rows[i].Tag=p;}if(list.Rows.Count>0)list.Rows[0].Selected=true;History();}
        list.SelectionChanged+=(s,e)=>History();history.SelectionChanged+=(s,e)=>Buttons();search.TextChanged+=(s,e)=>Filter();Filter();dialog.ShowDialog(this);
    }
    void BuildRolesPage(){
        var page=Page("Rubrica_MANSIONI","Mansioni aziendali");
        hints.SetToolTip(page.Controls.OfType<Label>().First(),"Le varianti con addetto alle emergenze vengono create automaticamente.");
        var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White};roleGrid=g;UiTheme.StyleGrid(g);UiTheme.StyleRubricGrid(g);g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;
        g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Mansione",FillWeight=45,SortMode=DataGridViewColumnSortMode.NotSortable});g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Variante automatica",FillWeight=55,SortMode=DataGridViewColumnSortMode.NotSortable});g.Columns.Add(new DataGridViewButtonColumn{HeaderText="",AutoSizeMode=DataGridViewAutoSizeColumnMode.None,Width=ActionColumnWidth(g),FlatStyle=FlatStyle.Flat});
        var frame=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(8),BackColor=Color.White};frame.Controls.Add(g);page.Controls.Add(frame);frame.BringToFront();
        BuildDynamicControls(page,g,"Rubrica_MANSIONI");
        WireActionColumn(g,2,row=>{if(IsDraft(row))EditRole();else DeleteRole(CellText(row,0));},row=>!IsDraft(row)&&ProtectedRole(CellText(row,0)));
        RefreshRoleGrid();
    }
    static bool ProtectedRole(string name)=>new[]{PersonnelRules.Roles[0],PersonnelRules.Roles[2],PersonnelRules.Roles[4]}.Contains(name,StringComparer.OrdinalIgnoreCase);
    void RefreshRoleGrid(){if(roleGrid is not { } g)return;g.Rows.Clear();foreach(var role in PersonnelRules.BaseRoles(catalog)){int i=g.Rows.Add(role,PersonnelRules.WithEmergency(role,true),"");g.Rows[i].Cells[2].ToolTipText=ProtectedRole(role)?"Mansione protetta":"Elimina mansione";}int last=g.Rows.Add();g.Rows[last].Tag=DraftRow;g.Rows[last].Cells[2].ToolTipText="Aggiungi mansione";}
    void EditRole(string? oldRole=null){
        if(oldRole!=null&&ProtectedRole(oldRole))return;if(!Save(true))return;
        using var dialog=new Form{Text=oldRole==null?"Nuova mansione":"Rinomina mansione",StartPosition=FormStartPosition.CenterParent,Size=new Size(650,350),MinimumSize=new Size(500,300),BackColor=Bg,Font=Font,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false};
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(16)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(var style in new[]{new RowStyle(SizeType.Absolute,42),new RowStyle(SizeType.Absolute,46),new RowStyle(SizeType.Percent,100),new RowStyle(SizeType.Absolute,62)})body.RowStyles.Add(style);dialog.Controls.Add(body);
        body.Controls.Add(new Label{Text="Nome della mansione di base",Dock=DockStyle.Fill,ForeColor=Navy,TextAlign=ContentAlignment.MiddleLeft},0,0);
        var entry=new TextBox{Dock=DockStyle.Fill,Text=oldRole??"",MaxLength=150,PlaceholderText="Es. Muratore"};body.Controls.Add(entry,0,1);
        var preview=new Label{Dock=DockStyle.Fill,ForeColor=Navy,BackColor=Color.White,Padding=new Padding(10)};body.Controls.Add(preview,0,2);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};body.Controls.Add(actions,0,3);
        string name="";bool valid=false;var ok=AddButton(actions,"Conferma",()=>{if(valid)dialog.DialogResult=DialogResult.OK;},true,height:44);var cancel=AddButton(actions,"Annulla",()=>dialog.Close(),height:44);dialog.AcceptButton=ok;
        if(IsRubric(active)){ok.RubricStyle=true;ok.BackColor=UiTheme.RubricAccent;cancel.RubricStyle=true;cancel.BackColor=UiTheme.RubricIdle;cancel.ForeColor=UiTheme.RubricDark;preview.ForeColor=UiTheme.RubricDark;}
        void Preview(){name=PersonnelRules.NormalizeBase(entry.Text);bool duplicate=PersonnelRules.BaseRoles(catalog).Any(x=>x.Equals(name,StringComparison.OrdinalIgnoreCase)&&!x.Equals(oldRole,StringComparison.OrdinalIgnoreCase));valid=PersonnelRules.ValidCustom(name)&&!duplicate&&PersonnelRules.Group(name).Length==0;ok.Enabled=valid;preview.Text=duplicate?"Mansione già presente.":PersonnelRules.Group(name).Length>0?"Direttore tecnico e capocantiere sono mansioni protette. Utilizza le voci predefinite.":!valid?"Inserisci solo la mansione di base, senza la dicitura addetto alle emergenze.":"Voci disponibili nel menu:\n"+name+"\n"+PersonnelRules.WithEmergency(name,true);}
        entry.TextChanged+=(a,b)=>Preview();Preview();if(dialog.ShowDialog(this)!=DialogResult.OK||!valid)return;
        if(name.Length>0)name=char.ToUpper(name[0],Italian)+name[1..];
        var next=new List<string>(catalog.CustomRoles??new List<string>());if(oldRole==null)next.Add(name);else{int i=next.FindIndex(x=>x.Equals(oldRole,StringComparison.OrdinalIgnoreCase));if(i<0)return;next[i]=name;}
        if(!StoreRoles(next))return;
        if(oldRole!=null)foreach(var row in model.Workers)if(PersonnelRules.BaseRole(PosData.Cell(row,1)).Equals(oldRole,StringComparison.OrdinalIgnoreCase))row[1]=PersonnelRules.WithEmergency(name,PersonnelRules.Emergency(row[1]));
        RefreshRolesAfterEdit();
    }
    bool StoreRoles(List<string> next){var prior=catalog.CustomRoles;catalog.CustomRoles=next;try{catalog.Save(PosCatalog.PathFor(layout));return true;}catch(Exception ex){catalog.CustomRoles=prior;Error(ex.Message);return false;}}
    void DeleteRole(string name){if(ProtectedRole(name)||!Save(true))return;if(model.Workers.Any(w=>PersonnelRules.BaseRole(PosData.Cell(w,1)).Equals(name,StringComparison.OrdinalIgnoreCase))){Error("Mansione assegnata a un lavoratore. Modifica prima l'assegnazione nella scheda Lavoratori.");return;}
        if(MessageBox.Show(this,"Eliminare "+name+" e la variante emergenze? I POS già archiviati rimangono invariati.","Elimina mansione",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        if(StoreRoles((catalog.CustomRoles??new List<string>()).Where(x=>!x.Equals(name,StringComparison.OrdinalIgnoreCase)).ToList()))RefreshRolesAfterEdit();
    }
    void RefreshRolesAfterEdit(){bool old=loading;loading=true;try{RefreshRoleGrid();LoadGrid("Dati_Lavoratori",model.Workers);RefreshChoices();}finally{loading=old;}Mark();RefreshAllCounters();Save(true);}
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
        var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White};UiTheme.StyleGrid(g);g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders;g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Scheda",FillWeight=25,SortMode=DataGridViewColumnSortMode.NotSortable});g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Dato da correggere",FillWeight=75,SortMode=DataGridViewColumnSortMode.NotSortable});body.Controls.Add(g,0,1);
        foreach(var issue in errors){int i=g.Rows.Add(TabTitles.TryGetValue(issue.Page,out var title)?title:"Modello Word",issue.Message);g.Rows[i].Tag=issue;}
        PosIssue? target=null;void Correct(){if(g.CurrentRow?.Tag is PosIssue issue){target=issue;dialog.Close();}}g.CellDoubleClick+=(s,e)=>{if(e.RowIndex>=0)Correct();};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};body.Controls.Add(actions,0,2);AddButton(actions,"Correggi",Correct,true,height:44);AddButton(actions,"Chiudi",()=>dialog.Close(),height:44);dialog.ShowDialog(this);
        if(target!=null){if(pages.ContainsKey(target.Page)){ShowPage(target.Page);if(target.Page==DescriptionRules.Page)descriptionEditor?.GoTo(target.Key);else if(target.Key is "TEL_DT" or "EMAIL_DT" or "TEL_CC" or "EMAIL_CC"){ShowPage("Rubrica_PERSONALE");string group=target.Key.EndsWith("DT",StringComparison.Ordinal)?"DT":"CC";var w=model.Workers.FirstOrDefault(x=>PosData.Yes(PosData.Cell(x,2))&&WorkerGroup(PosData.Cell(x,1))==group);if(w!=null){var people=grids["Rubrica_PERSONALE"];var row=people.Rows.Cast<DataGridViewRow>().FirstOrDefault(r=>Equals(r.Tag,PosData.Cell(w,4)));if(row!=null){people.CurrentCell=row.Cells[target.Key.StartsWith("TEL",StringComparison.Ordinal)?1:2];people.Focus();}}}else if(revealFields.TryGetValue(target.Key,out var reveal))reveal();}else OpenFolder(layout.Templates);}
    }
    void Generate(){
        if(generating)return;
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
        if(failure!=null){status.Text="Generazione POS non riuscita";throw new InvalidOperationException(failure.Message,failure);}
        return output??throw new InvalidOperationException("Il documento Word non è stato generato.");
    }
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
    bool hovering;
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovering=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovering=false;Invalidate();}
    public RoundedButton(){Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseVisualStyleBackColor=false;}
    protected override void OnPaint(PaintEventArgs e){if(Width<3||Height<3)return;var g=e.Graphics;g.Clear(Parent?.BackColor??Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;using var path=RoundedGeometry.Path(new Rectangle(0,0,Width-1,Height-1),CardMode?12:8);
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
        var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;var area=ClientRectangle;
        if(Image!=null){int tw=TextRenderer.MeasureText(Text,Font).Width;int x=Math.Max(8,(Width-Image.Width-6-tw)/2);g.DrawImage(Image,x,(Height-Image.Height)/2,Image.Width,Image.Height);area=new Rectangle(x+Image.Width+6,0,Width-x-Image.Width-12,Height);}
        TextRenderer.DrawText(g,Text,Font,area,Enabled?ForeColor:Color.FromArgb(135,148,155),flags);if(Focused&&ShowFocusCues){var r=ClientRectangle;r.Inflate(-5,-5);ControlPaint.DrawFocusRectangle(g,r,ForeColor,BackColor);}}
}
