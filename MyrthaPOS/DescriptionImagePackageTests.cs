using System.IO.Compression;
using System.Xml.Linq;
using System.Drawing;
using System.Drawing.Imaging;

namespace MyrthaPOS;
internal static class DescriptionImagePackageTests
{
    public static void Run(Action<bool,string> require)
    {
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main",wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing",a="http://schemas.openxmlformats.org/drawingml/2006/main",pic="http://schemas.openxmlformats.org/drawingml/2006/picture",rel="http://schemas.openxmlformats.org/package/2006/relationships",ct="http://schemas.openxmlformats.org/package/2006/content-types";
        XNamespace r="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        string file=Path.Combine(Path.GetTempPath(),"myrtha-embed-test-"+Guid.NewGuid().ToString("N")+".docx");
        byte[] Bytes(ImageFormat format){using var bmp=new Bitmap(40,30);using var ms=new MemoryStream();bmp.Save(ms,format);return ms.ToArray();}
        var jpg=Bytes(ImageFormat.Jpeg);var png=Bytes(ImageFormat.Png);
        double cm=72d/2.54;
        var marker=DescriptionImagePackage.NewMarker();var pair=DescriptionImagePackage.NewMarker();var originalMarker=DescriptionImagePackage.NewMarker();
        var single=new DescriptionImagePackage.Picture("legnano1.jpg","Didascalia singola",jpg,".jpg",16*cm,343.85);
        var left=new DescriptionImagePackage.Picture("sinistra.png","Sinistra",png,".png",7.5*cm,7.5*cm*3/4);
        var right=left with {Name="destra.png",Caption="Destra"};
        var plans=new List<DescriptionImagePackage.Block>{new(marker,"Calibri",new[]{single},0),new(pair,"Calibri",new[]{left,right},cm)};
        XElement Para(string text)=>new(w+"p",new XElement(w+"r",new XElement(w+"t",text)));
        var originalPlan=new[]{new DescriptionImagePackage.Block(originalMarker,"Calibri",new[]{new DescriptionImagePackage.Picture("original.png","",png,".png",8*cm,6*cm)},0)};
        void Write(ZipArchive z,string name,XDocument xml){using var stream=z.CreateEntry(name).Open();xml.Save(stream);}
        XDocument Read(ZipArchive z,string name){using var stream=z.GetEntry(name)!.Open();return XDocument.Load(stream);}
        try
        {
            using(var zip=ZipFile.Open(file,ZipArchiveMode.Create))
            {
                Write(zip,"word/document.xml",new XDocument(new XElement(w+"document",new XElement(w+"body",Para("Prima"),Para(originalMarker),Para(marker),Para("Tra le immagini"),Para(pair),Para("Dopo"),new XElement(w+"sectPr")))));
                Write(zip,"word/_rels/document.xml.rels",new XDocument(new XElement(rel+"Relationships")));
                Write(zip,"_rels/.rels",new XDocument(new XElement(rel+"Relationships",new XElement(rel+"Relationship",new XAttribute("Id","rId1"),new XAttribute("Type",r.NamespaceName+"/officeDocument"),new XAttribute("Target","word/document.xml")))));
                Write(zip,"[Content_Types].xml",new XDocument(new XElement(ct+"Types",new XElement(ct+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),new XElement(ct+"Default",new XAttribute("Extension","xml"),new XAttribute("ContentType","application/xml")),new XElement(ct+"Default",new XAttribute("Extension","png"),new XAttribute("ContentType","image/png")),new XElement(ct+"Override",new XAttribute("PartName","/word/document.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml")))));
            }
            DescriptionImagePackage.Insert(file,originalPlan);DescriptionImagePackage.Verify(file,originalPlan,true);
            XElement originalSaved;using(var zip=ZipFile.OpenRead(file))originalSaved=new XElement(Read(zip,"word/document.xml").Root!.Element(w+"body")!.Elements(w+"p").ElementAt(1));
            DescriptionImagePackage.Insert(file,plans);DescriptionImagePackage.Verify(file,plans,true);DescriptionImagePackage.Verify(file,plans);
            using(var zip=ZipFile.OpenRead(file))
            {
                var xml=Read(zip,"word/document.xml");var body=xml.Root!.Element(w+"body")!;
                require(body.Elements(w+"p").First().Descendants(w+"t").Single().Value=="Prima"&&body.Descendants(w+"t").Any(t=>t.Value=="Dopo"),"FIX 7: ordine dei paragrafi conservato");
                require(XNode.DeepEquals(originalSaved,body.Elements(w+"p").ElementAt(1)),"FIX 7: disegno preesistente non alterato");
                var pictures=body.Descendants(wp+"inline").Skip(1).ToList();
                require(pictures.Count==3&&pictures.Select(x=>(uint)x.Element(wp+"docPr")!.Attribute("id")!).Distinct().Count()==3&&!pictures.Any(x=>(uint)x.Element(wp+"docPr")!.Attribute("id")! ==1),"FIX 7: tre immagini e ID univoci");
                require((long)pictures[0].Element(wp+"extent")!.Attribute("cx")! ==5760000L&&pictures.Skip(1).All(x=>(long)x.Element(wp+"extent")!.Attribute("cx")! ==2700000L),"FIX 7: 16 cm e 7,5 cm esatti senza COM");
                require(pictures.All(x=>x.Descendants(pic+"pic").Elements(pic+"spPr").Elements(a+"xfrm").Elements(a+"ext").Single().Attribute("cx")!.Value==x.Element(wp+"extent")!.Attribute("cx")!.Value),"FIX 7: dimensioni interne ed esterne coincidenti");
                var table=body.Element(w+"tbl")!;var grid=table.Element(w+"tblGrid")!.Elements().Select(x=>(int)x.Attribute(w+"w")!).ToArray();
                require(grid.Length==3&&grid[0]==grid[2]&&Math.Abs(grid[1]-cm*20)<1&&table.Descendants(w+"cantSplit").Any()&&table.Descendants(w+"tblLayout").Any(x=>(string?)x.Attribute(w+"val")=="fixed"),"FIX 7: tabella invisibile con distanza 1 cm e righe non divisibili");
                require(table.Descendants(w+"tc").First().Descendants(w+"t").Single().Value=="Sinistra"&&table.Descendants(w+"tc").Last().Descendants(w+"t").Single().Value=="Destra","FIX 7: didascalie indipendenti sotto le immagini");
                require(!body.Descendants(w+"t").Any(x=>x.Value.Contains(marker)||x.Value.Contains(pair)),"FIX 7: nessun marcatore nel testo");
                require(Read(zip,"word/_rels/document.xml.rels").Root!.Elements().Count()==4&&zip.Entries.Count(x=>x.FullName.StartsWith("word/media/"))==4,"FIX 7: tre media aggiunti senza sovrascrivere quello originale");
                require(Read(zip,"[Content_Types].xml").Root!.Elements().Any(x=>(string?)x.Attribute("ContentType")=="image/jpeg"),"FIX 7: tipo MIME JPEG registrato");
            }
            bool missing=false;try{DescriptionImagePackage.Insert(file,plans);}catch(InvalidDataException){missing=true;}require(missing,"FIX 7: blocca marcatori mancanti anziché perdere immagini");
        }
        finally{File.Delete(file);}
    }
}
