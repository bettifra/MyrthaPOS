using System.Drawing;
using System.Drawing.Imaging;

namespace MyrthaPOS;
internal sealed class PosDescription
{
    public List<DescriptionBlock> Site {get;set;}=new();
    public List<DescriptionBlock> Contract {get;set;}=new();
    public List<DescriptionBlock> Subcontract {get;set;}=new();
    public string SubMode {get;set;}="";
    public List<DescriptionBlock> Blocks(int section)=>section switch{0=>Site,1=>Contract,2=>Subcontract,_=>throw new ArgumentOutOfRangeException(nameof(section))};
}
internal sealed class DescriptionBlock
{
    public string Kind {get;set;}="text";
    public string Text {get;set;}="";
    public string Rtf {get;set;}="";
    public int Width {get;set;}=12;
    public string Ratio {get;set;}="4:3";
    public List<DescriptionImage> Images {get;set;}=new();
    [System.Text.Json.Serialization.JsonIgnore]
    public string Summary=>Kind switch{"image" or "pair"=>string.Join("  |  ",Images.Select(x=>x.Name)),"break"=>"Nuova pagina",_=>Text.Replace('\r',' ').Replace('\n',' ').Trim()};
}
internal sealed class DescriptionImage
{
    public string Name {get;set;}="";
    public string Caption {get;set;}="";
    public byte[] Bytes {get;set;}=Array.Empty<byte>(); // PNG autonomo; incluso nel JSON di ogni revisione
    public Image Open(){using var s=new MemoryStream(Bytes);using var image=Image.FromStream(s,true,true);return new Bitmap(image);}
    public static DescriptionImage FromFile(string path){using var image=Image.FromFile(path);return FromImage(image,Path.GetFileName(path));}
    public static DescriptionImage FromImage(Image image,string name){
        if(image.Width<=0||image.Height<=0)throw new InvalidDataException("Immagine non valida.");
        // Mantiene risoluzione e proporzioni; orientamento EXIF, se presente.
        using var normalized=(Image)image.Clone();
        if(normalized.PropertyIdList.Contains(0x112)){
            var item=normalized.GetPropertyItem(0x112);if(item?.Value is {Length:>=2} bytes){int orientation=BitConverter.ToUInt16(bytes,0);var rotate=orientation switch{2=>RotateFlipType.RotateNoneFlipX,3=>RotateFlipType.Rotate180FlipNone,4=>RotateFlipType.Rotate180FlipX,5=>RotateFlipType.Rotate90FlipX,6=>RotateFlipType.Rotate90FlipNone,7=>RotateFlipType.Rotate270FlipX,8=>RotateFlipType.Rotate270FlipNone,_=>RotateFlipType.RotateNoneFlipNone};normalized.RotateFlip(rotate);}
        }
        using var bitmap=new Bitmap(normalized.Width,normalized.Height,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.White);g.DrawImage(normalized,new Rectangle(0,0,bitmap.Width,bitmap.Height));}
        using var s=new MemoryStream();bitmap.Save(s,ImageFormat.Png);return new(){Name=name,Bytes=s.ToArray()};
    }
}
internal static class DescriptionRules
{
    public const string Page="Descrizione";
    public static readonly string[] Titles={"Descrizione dei lavori","Descrizione delle lavorazioni oggetto dell’appalto","Subappalto"};
    public static readonly string[] Keys={"DESCRIZIONE_LAVORI","DESCRIZIONE_APPALTO","DESCRIZIONE_SUBAPPALTO"};
    public static readonly string[] Modes={"Nessun subappalto","Subappalto parziale","Subappalto di tutte le attività di montaggio"};
    public static string Declaration(string mode)=>mode switch{"none"=>"Non è previsto il ricorso al subappalto.","partial"=>"È previsto il subappalto di parte delle attività oggetto dell’appalto.","total"=>"Tutte le attività di montaggio saranno subappaltate.",_=>""};
    public static double Ratio(string ratio)=>ratio switch{"16:9"=>16d/9,"4:3"=>4d/3,"1:1"=>1d,_=>throw new InvalidDataException("Formato immagini non valido.")};
    public static (double Width,double Height) Fit(double width,double height,double maxWidth,double maxHeight){if(width<=0||height<=0||maxWidth<=0||maxHeight<=0)throw new InvalidDataException("Dimensioni immagine non valide.");double scale=Math.Min(maxWidth/width,maxHeight/height);return(width*scale,height*scale);}
    public static List<PosIssue> Check(PosData p){var result=new List<PosIssue>();var d=p.Description;
        void Error(int section,string text)=>result.Add(new(Page,Keys[section],Titles[section]+": "+text));
        for(int i=0;i<3;i++){
            var blocks=d.Blocks(i);if(i<2&&!blocks.Any(b=>b.Kind=="text"&&!string.IsNullOrWhiteSpace(b.Text)))Error(i,"inserisci almeno un testo descrittivo.");
            foreach(var b in blocks){
                if(b.Kind is "image" or "pair"){
                    if(i==2){Error(i,"le immagini non sono previste in questa sezione.");continue;}
                    if(b.Images.Count!=(b.Kind=="pair"?2:1)||b.Images.Any(x=>x.Bytes.Length==0))Error(i,"completa il blocco immagini.");
                    if(b.Kind=="image"&&b.Width is not (8 or 12 or 16))Error(i,"larghezza immagine non valida.");
                    if(b.Kind=="pair"&&b.Ratio is not ("16:9" or "4:3" or "1:1"))Error(i,"formato immagini affiancate non valido.");
                }else if(b.Kind is "text" or "heading"){if(string.IsNullOrWhiteSpace(b.Text))Error(i,"completa o rimuovi il blocco di testo vuoto.");}
                else if(b.Kind!="break")Error(i,"tipo di blocco non riconosciuto.");
            }
        }
        if(Declaration(d.SubMode).Length==0)Error(2,"dichiara la modalità di subappalto.");
        else if(d.SubMode=="none"&&p.SubCount>0)Error(2,"nessun subappalto dichiarato, ma sono previste imprese.");
        else if(d.SubMode!="none"&&p.SubCount==0)Error(2,"subappalto dichiarato, ma non sono previste imprese.");
        return result;
    }
    public static List<PosIssue> CheckMedia(PosData p){var result=new List<PosIssue>();for(int i=0;i<2;i++)foreach(var b in p.Description.Blocks(i))foreach(var img in b.Images){try{using var test=img.Open();if(test.Width<=0||test.Height<=0)throw new InvalidDataException("Dimensioni non valide");}catch(Exception){result.Add(new(Page,Keys[i],Titles[i]+": immagine non leggibile: "+img.Name));}}return result;}
    public static List<string> Warnings(PosData p)=>Enumerable.Range(0,2).Where(i=>!p.Description.Blocks(i).Any(b=>b.Kind is "image" or "pair")).Select(i=>Titles[i]+": nessuna immagine inserita.").ToList();
}
