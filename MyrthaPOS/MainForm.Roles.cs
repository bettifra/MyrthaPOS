using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal sealed partial class MainForm
{
    void BuildRolesPage(){
        var page=Page("Rubrica_MANSIONI","Mansioni aziendali");
        hints.SetToolTip(page.Controls.OfType<Label>().First(),"Le varianti con addetto alle emergenze vengono create automaticamente.");
        var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White};roleGrid=g;UiTheme.StyleGrid(g);UiTheme.StyleRubricGrid(g);g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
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
}
