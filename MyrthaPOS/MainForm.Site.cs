using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyrthaPOS;
internal sealed partial class MainForm
{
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
            var title=new RoundedButton{Text="▾   "+group.Item1,Dock=DockStyle.Top,Height=titleHeight,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,BackColor=UiTheme.Selection,ForeColor=Navy,Font=UiTheme.Font(13,FontStyle.Bold),Padding=new Padding(12,0,8,0),TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.Hand};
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
                    calendarButton=new RoundedButton{Text="",Image=ToolbarIcon("calendar",Teal),FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Teal,Cursor=Cursors.Hand,AccessibleName="Apri calendario: "+Labels[i],Margin=Padding.Empty};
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
        for(int i=0;i<PosData.MaxSubs;i++){t.RowStyles.Add(new RowStyle(SizeType.Absolute,0));var label=new Label{Text=$"Subappaltatore {i+1}",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Navy,Font=UiTheme.Font(12),Margin=new Padding(6,0,8,0)};subLabels[i]=label;t.Controls.Add(label,0,i+1);var cb=new ComboBox{DropDownStyle=ComboBoxStyle.DropDown,Anchor=AnchorStyles.Left,Margin=new Padding(3,6,3,6),Font=new Font("Segoe UI",12)};cb.TextChanged+=(s,e)=>{Mark();if(!loading)RefreshSubCounter();var company=model.SubDirectory.FirstOrDefault(x=>PosData.Cell(x,0).Equals(cb.Text,StringComparison.OrdinalIgnoreCase));hints.SetToolTip(cb,company==null?"Seleziona un’impresa dalla rubrica":string.Join("\n",new[]{PosData.Cell(company,1)+" "+PosData.Cell(company,2),PosData.Cell(company,3),PosData.Cell(company,4)}));};subs[i]=cb;t.Controls.Add(cb,1,i+1);}
        bool fittingSubs=false;
        void FitSubChoices(){if(fittingSubs||t.ColumnCount<2)return;int[] widths=t.GetColumnWidths();if(widths.Length<2)return;int available=Math.Max(40,widths[1]-12);int target=Math.Min(available,Math.Max(360,(int)(560*DeviceDpi/96f)));fittingSubs=true;try{foreach(var cb in subs)if(cb.Width!=target)cb.Width=target;}finally{fittingSubs=false;}}
        void FitSubMenu(ComboBox cb){int widest=cb.Items.Cast<object>().Select(x=>TextRenderer.MeasureText(Convert.ToString(x)??"",cb.Font).Width).DefaultIfEmpty(0).Max();cb.DropDownWidth=Math.Min(Screen.FromControl(t).WorkingArea.Width-24,Math.Max(cb.Width,widest+SystemInformation.VerticalScrollBarWidth+20));}
        t.SizeChanged+=(s,e)=>FitSubChoices();t.DpiChangedAfterParent+=(s,e)=>FitSubChoices();foreach(var cb in subs)cb.DropDown+=(s,e)=>FitSubMenu(cb);
        count.SelectedIndexChanged+=(s,e)=>{EnableSubs();Mark();if(!loading)RefreshSubCounter();};EnableSubs();FitSubChoices();
        var tools=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Height=Math.Max(56,Font.Height+32),BackColor=Bg,Margin=Padding.Empty};
        AddButton(tools,"Apri rubrica",()=>ShowPage("Rubrica_SUB"),icon:"book",height:44);p.Controls.Add(tools);tools.SendToBack();scroll.BringToFront();
    }
}
