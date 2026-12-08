using System.Drawing;
using System.Windows.Forms;

namespace MyrthaPOS;
// Local preview: never starts Word, does not modify the project or write files.
internal static class QuickDescriptionPreview
{
    public static void Show(Control owner,PosData data,int section,string[] companies){
        var area=Screen.FromControl(owner).WorkingArea;int dpi=owner.DeviceDpi;int S(int n)=>(int)Math.Ceiling(n*Math.Max(1f,dpi/96f));
        using var form=new Form{Text="Anteprima rapida · "+DescriptionRules.Titles[section],StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.None,Font=UiTheme.Font(11),BackColor=UiTheme.Background,Size=new Size(Math.Min(S(900),area.Width-24),Math.Min(S(800),area.Height-24)),MinimumSize=new Size(Math.Min(S(450),area.Width-24),Math.Min(S(400),area.Height-24)),ShowInTaskbar=false};
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(S(10))};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,S(60)));form.Controls.Add(shell);
        shell.Controls.Add(new Label{AutoSize=true,Text="Anteprima locale indicativa · La paginazione definitiva è quella di Word",ForeColor=UiTheme.Navy},0,0);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=UiTheme.Alternate};shell.Controls.Add(scroll,0,1);
        var page=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Color.White,Padding=new Padding(S(18)),Location=new Point(S(8),S(8))};scroll.Controls.Add(page);
        var pics=new List<PictureBox>();var widths=new List<Action<int>>();int contentWidth=Math.Max(S(200),Math.Min(S(680),form.ClientSize.Width-S(90)));
        void AddText(string text,string rtf="",bool heading=false){
            var rich=new RichEditor{ReadOnly=false,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Color.Black,Font=UiTheme.Font(11,heading?FontStyle.Bold:FontStyle.Regular),Width=contentWidth,Height=S(50),Multiline=true,DetectUrls=false,ScrollBars=RichTextBoxScrollBars.None,WordWrap=true,TabStop=false,Margin=new Padding(0,S(5),0,S(5))};
            rich.ContentsResized+=(a,b)=>{int h=Math.Max(S(24),b.NewRectangle.Height+S(12));if(rich.Height!=h)rich.Height=h;};
            if(rtf.Length>0){try{rich.Rtf=rtf;}catch(ArgumentException){rich.Text=text;}}else rich.Text=text;
            rich.SelectAll();rich.Justify();rich.Select(0,0);rich.ReadOnly=true;page.Controls.Add(rich);widths.Add(w=>rich.Width=w);
        }
        void AddImages(DescriptionBlock block){
            bool pair=block.Kind=="pair";if(block.Images.Count!=(pair?2:1))return;
            var row=new TableLayoutPanel{ColumnCount=pair?3:1,RowCount=2,Width=contentWidth,AutoSize=false,Margin=new Padding(0,S(8),0,S(12))};row.RowStyles.Add(new RowStyle(SizeType.Absolute,100));row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            if(pair){row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46.875f));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,6.25f));row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46.875f));}else row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var labels=new List<Label>();var images=new List<PictureBox>();
            for(int i=0;i<block.Images.Count;i++){var item=block.Images[i];var picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Margin=Padding.Empty,BackColor=Color.White};try{picture.Image=item.Thumbnail(1200,900);}catch{picture.BackColor=UiTheme.Selection;}pics.Add(picture);images.Add(picture);int col=pair?i*2:0;row.Controls.Add(picture,col,0);var label=new Label{Dock=DockStyle.Fill,Text=item.Caption,Font=UiTheme.Font(9,FontStyle.Italic),TextAlign=ContentAlignment.TopCenter,Margin=new Padding(0,S(4),0,0)};labels.Add(label);row.Controls.Add(label,col,1);}
            void Fit(int w){row.Width=w;int frameWidth=pair?(int)(w*.46875):Math.Max(1,(int)(w*Math.Min(16,block.Width)/16d));double ratio=pair?DescriptionRules.Ratio(block.Ratio):images[0].Image is Image img?(double)img.Width/img.Height:1.5;int height=Math.Max(S(40),Math.Min(S(760),(int)(frameWidth/ratio)));row.RowStyles[0].Height=height;if(!pair){int margin=Math.Max(0,(w-frameWidth)/2);images[0].Margin=new Padding(margin,0,margin,0);}int cap=labels.Select(l=>string.IsNullOrWhiteSpace(l.Text)?0:TextRenderer.MeasureText(l.Text,l.Font,new Size(frameWidth,int.MaxValue),TextFormatFlags.WordBreak).Height+S(10)).DefaultIfEmpty(0).Max();row.Height=height+cap;}
            page.Controls.Add(row);widths.Add(Fit);Fit(contentWidth);
        }
        AddText(DescriptionRules.Titles[section],heading:true);
        if(section==2)AddText(DescriptionRules.Declaration(data.Description.SubMode));
        if(section!=2||data.Description.SubMode!="none")foreach(var b in data.Description.Blocks(section)){switch(b.Kind){case "text":AddText(b.Text,b.Rtf);break;case "heading":AddText(b.Text,heading:true);break;case "image":case "pair":AddImages(b);break;case "break":AddText("— Interruzione di pagina —",heading:true);break;}}
        if(section==2&&data.Description.SubMode!="none"&&companies.Length>0){AddText("In particolare, interverranno le imprese:");AddText(string.Join("\n",companies.Select(x=>"•  "+x)));}
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};footer.Controls.Add(DescriptionEditor.Cmd("Chiudi",()=>form.Close(),true));shell.Controls.Add(footer,0,2);
        void ResizePage(){int w=Math.Max(S(200),Math.Min(S(680),scroll.ClientSize.Width-S(64)));if(w==contentWidth)return;contentWidth=w;page.SuspendLayout();try{foreach(var resize in widths)resize(w);}finally{page.ResumeLayout(true);}}
        scroll.SizeChanged+=(s,e)=>ResizePage();form.Shown+=(s,e)=>ResizePage();try{form.ShowDialog(owner);}finally{foreach(var picture in pics){var img=picture.Image;picture.Image=null;img?.Dispose();}}
    }
}
