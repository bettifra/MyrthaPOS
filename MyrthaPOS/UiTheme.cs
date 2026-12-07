using System.Drawing;
using System.Windows.Forms;
namespace MyrthaPOS;
internal static class UiTheme
{
    public static readonly Color Navy=Color.FromArgb(20,54,72),Teal=Color.FromArgb(0,111,137),Background=Color.FromArgb(237,243,245),Selection=Color.FromArgb(214,231,237),Alternate=Color.FromArgb(244,247,249);
    // Palette delle rubriche aziendali: distinta dall'ambiente operativo POS.
    public static readonly Color RubricAccent=Color.FromArgb(40,103,96),RubricDark=Color.FromArgb(35,86,79),RubricSelection=Color.FromArgb(221,233,231),RubricIdle=Color.FromArgb(239,245,243);
    public static void StyleRubricGrid(DataGridView g){
        g.ColumnHeadersDefaultCellStyle.BackColor=RubricDark;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor=RubricDark;
        g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor=Color.White;
        g.DefaultCellStyle.SelectionBackColor=RubricSelection;
        g.DefaultCellStyle.SelectionForeColor=Navy;
        g.AlternatingRowsDefaultCellStyle.SelectionBackColor=RubricSelection;
        g.AlternatingRowsDefaultCellStyle.SelectionForeColor=Navy;
        g.EnableHeadersVisualStyles=false;
    }
    public static Font Font(float size,FontStyle style=FontStyle.Regular)=>new("Segoe UI",size,style);
    public static void StyleGrid(DataGridView g){g.Font=Font(12);g.DefaultCellStyle.Font=g.Font;g.DefaultCellStyle.ForeColor=Navy;g.DefaultCellStyle.SelectionBackColor=Selection;g.DefaultCellStyle.SelectionForeColor=Navy;g.DefaultCellStyle.WrapMode=DataGridViewTriState.True;g.DefaultCellStyle.Padding=new Padding(5,5,5,5);g.AlternatingRowsDefaultCellStyle.BackColor=Alternate;g.AlternatingRowsDefaultCellStyle.SelectionBackColor=Selection;g.AlternatingRowsDefaultCellStyle.SelectionForeColor=Navy;g.ColumnHeadersDefaultCellStyle.BackColor=Navy;g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.SelectionBackColor=Navy;g.ColumnHeadersDefaultCellStyle.SelectionForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.Font=Font(12,FontStyle.Bold);g.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.True;g.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.EnableResizing;g.ColumnHeadersHeight=Math.Max(56,g.ColumnHeadersDefaultCellStyle.Font.Height*2+12);g.RowTemplate.MinimumHeight=Math.Max(42,g.Font.Height+18);g.RowTemplate.Height=g.RowTemplate.MinimumHeight;g.EnableHeadersVisualStyles=false;}
}
