using System.IO.Compression;
using System.Xml.Linq;
using System.Globalization;

namespace MyrthaPOS;

// No Word COM objects enter this module. Pictures are ordinary embedded OPC parts.
internal static class DescriptionImagePackage
{
    internal sealed record Picture(string Name,string Caption,byte[] Bytes,string Extension,double Width,double Height);
    internal sealed record Block(string Marker,string Font,IReadOnlyList<Picture> Pictures,double Gap);
    static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    static readonly XNamespace WP="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    static readonly XNamespace A="http://schemas.openxmlformats.org/drawingml/2006/main";
    static readonly XNamespace P="http://schemas.openxmlformats.org/drawingml/2006/picture";
    static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace Rel="http://schemas.openxmlformats.org/package/2006/relationships";
    static readonly XNamespace Ct="http://schemas.openxmlformats.org/package/2006/content-types";
    const string DocumentPath="word/document.xml", RelPath="word/_rels/document.xml.rels", TypesPath="[Content_Types].xml";
    const string MarkerPrefix="MyrthaPOSImageBlock";
    internal static string NewMarker()=>MarkerPrefix+Guid.NewGuid().ToString("N");
    static string PictureName(Block block,int index)=>block.Marker+"_"+index.ToString(CultureInfo.InvariantCulture);
    static string Alt(Picture image)=>string.IsNullOrWhiteSpace(image.Caption)?image.Name:image.Caption;
    internal static long Emu(double points)=>checked((long)Math.Round(points*12700d));
    static int Twips(double points)=>checked((int)Math.Round(points*20d));
    static XElement Val(string tag,object value)=>new(W+tag,new XAttribute(W+"val",value));
    static XElement Size(string tag,int width)=>new(W+tag,new XAttribute(W+"w",width),new XAttribute(W+"type","dxa"));
    static XDocument Read(ZipArchive zip,string path){using var s=(zip.GetEntry(path)??throw new InvalidDataException("Parte DOCX mancante: "+path)).Open();return XDocument.Load(s,LoadOptions.PreserveWhitespace);}
    static void Write(ZipArchive zip,string path,XDocument xml){zip.GetEntry(path)?.Delete();using var s=zip.CreateEntry(path,CompressionLevel.Optimal).Open();xml.Save(s,SaveOptions.DisableFormatting);}
    static string Text(XElement paragraph)=>string.Concat(paragraph.Descendants(W+"t").Select(t=>t.Value));
    static XElement ParagraphProperties(int before,int after,bool keepNext=false)=>new(W+"pPr",
        Val("keepNext",keepNext?1:0),Val("keepLines",1),Val("pageBreakBefore",0),Val("widowControl",1),
        new XElement(W+"numPr",Val("numId",0)),
        new XElement(W+"spacing",new XAttribute(W+"before",before),new XAttribute(W+"after",after),new XAttribute(W+"line",240),new XAttribute(W+"lineRule","auto")),
        new XElement(W+"ind",new XAttribute(W+"left",0),new XAttribute(W+"right",0),new XAttribute(W+"firstLine",0)),Val("jc","center"),Val("outlineLvl",9));
    static XElement Caption(Picture image,string font)=>new(W+"p",ParagraphProperties(80,240),
        new XElement(W+"r",new XElement(W+"rPr",new XElement(W+"rFonts",new XAttribute(W+"ascii",font),new XAttribute(W+"hAnsi",font),new XAttribute(W+"cs",font)),Val("b",0),Val("i",1),Val("color","000000"),Val("sz",18),Val("szCs",18),Val("u","none")),
            image.Caption.Replace("\r\n","\n").Replace('\r','\n').Split('\n').SelectMany((line,i)=>i==0?new[]{new XElement(W+"t",new XAttribute(XNamespace.Xml+"space","preserve"),line)}:new[]{new XElement(W+"br"),new XElement(W+"t",new XAttribute(XNamespace.Xml+"space","preserve"),line)})));
    static XElement Drawing(Picture image,string relationship,uint id,string name)
    {
        long cx=Emu(image.Width),cy=Emu(image.Height);
        if(cx<=0||cy<=0)throw new InvalidDataException("Dimensioni immagine non valide: "+image.Name);
        XElement Ext(XNamespace ns,string tag)=>new(ns+tag,new XAttribute("cx",cx),new XAttribute("cy",cy));
        var picture=new XElement(P+"pic",
            new XElement(P+"nvPicPr",new XElement(P+"cNvPr",new XAttribute("id",id),new XAttribute("name",name)),new XElement(P+"cNvPicPr",new XElement(A+"picLocks",new XAttribute("noChangeAspect",1)))),
            new XElement(P+"blipFill",new XElement(A+"blip",new XAttribute(R+"embed",relationship)),new XElement(A+"stretch",new XElement(A+"fillRect"))),
            new XElement(P+"spPr",new XElement(A+"xfrm",new XElement(A+"off",new XAttribute("x",0),new XAttribute("y",0)),Ext(A,"ext")),new XElement(A+"prstGeom",new XAttribute("prst","rect"),new XElement(A+"avLst"))));
        var inline=new XElement(WP+"inline",new XAttribute("distT",0),new XAttribute("distB",0),new XAttribute("distL",0),new XAttribute("distR",0),Ext(WP,"extent"),
            new XElement(WP+"effectExtent",new XAttribute("l",0),new XAttribute("t",0),new XAttribute("r",0),new XAttribute("b",0)),
            new XElement(WP+"docPr",new XAttribute("id",id),new XAttribute("name",name),new XAttribute("descr",Alt(image))),
            new XElement(WP+"cNvGraphicFramePr",new XElement(A+"graphicFrameLocks",new XAttribute("noChangeAspect",1))),
            new XElement(A+"graphic",new XElement(A+"graphicData",new XAttribute("uri",P.NamespaceName),picture)));
        return new XElement(W+"p",ParagraphProperties(120,string.IsNullOrWhiteSpace(image.Caption)?240:0,!string.IsNullOrWhiteSpace(image.Caption)),new XElement(W+"r",new XElement(W+"drawing",inline)));
    }
    static XElement Cell(int width,IEnumerable<XElement> paragraphs)=>new(W+"tc",new XElement(W+"tcPr",Size("tcW",width),Val("vAlign","top")),paragraphs);
    static XElement Pair(Block block,List<XElement>[] contents)
    {
        int left=Twips(block.Pictures[0].Width),right=Twips(block.Pictures[1].Width),gap=Twips(block.Gap);
        // Round cell widths upwards by one twip if needed, so pictures cannot overflow due to rounding.
        left=Math.Max(left,(int)Math.Ceiling(block.Pictures[0].Width*20));right=Math.Max(right,(int)Math.Ceiling(block.Pictures[1].Width*20));
        var borders=new XElement(W+"tblBorders",new[]{"top","left","bottom","right","insideH","insideV"}.Select(s=>new XElement(W+s,new XAttribute(W+"val","nil"))));
        var margins=new XElement(W+"tblCellMar",new[]{"top","left","bottom","right"}.Select(s=>Size(s,0)));
        return new XElement(W+"tbl",new XElement(W+"tblPr",Size("tblW",left+gap+right),Val("jc","center"),Size("tblCellSpacing",0),borders,Val("tblLayout","fixed"),margins),
            new XElement(W+"tblGrid",new[]{left,gap,right}.Select(n=>new XElement(W+"gridCol",new XAttribute(W+"w",n)))),
            new XElement(W+"tr",new XElement(W+"trPr",new XElement(W+"cantSplit")),Cell(left,contents[0]),Cell(gap,new[]{new XElement(W+"p",ParagraphProperties(0,0))}),Cell(right,contents[1])));
    }
    internal static void Insert(string path,IReadOnlyList<Block> blocks)
    {
        if(blocks.Count==0)return;
        using var zip=ZipFile.Open(path,ZipArchiveMode.Update);
        var doc=Read(zip,DocumentPath);var rels=Read(zip,RelPath);var types=Read(zip,TypesPath);
        var body=doc.Root?.Element(W+"body")??throw new InvalidDataException("Corpo DOCX mancante.");
        var relRoot=rels.Root??throw new InvalidDataException("Relazioni DOCX mancanti.");var typeRoot=types.Root??throw new InvalidDataException("Tipi DOCX mancanti.");
        var ids=relRoot.Elements(Rel+"Relationship").Select(e=>(string?)e.Attribute("Id")??"").ToHashSet(StringComparer.Ordinal);
        var partNames=zip.Entries.Select(e=>e.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // IDs must not collide with existing drawings, including those in headers/footers.
        var drawingIds=new HashSet<uint>();
        foreach(var entry in zip.Entries.Where(e=>e.FullName.StartsWith("word/",StringComparison.Ordinal)&&e.FullName.EndsWith(".xml",StringComparison.Ordinal)))
        {using var stream=entry.Open();var xml=XDocument.Load(stream);foreach(var pr in xml.Descendants(WP+"docPr"))if(uint.TryParse((string?)pr.Attribute("id"),NumberStyles.None,CultureInfo.InvariantCulture,out uint id))drawingIds.Add(id);}
        uint nextId=1;
        var locations=body.Elements(W+"p").GroupBy(Text).ToDictionary(g=>g.Key,g=>g.ToList(),StringComparer.Ordinal);
        foreach(var block in blocks)
        {
            if(!locations.TryGetValue(block.Marker,out var matches)||matches.Count!=1||matches[0].Parent!=body)throw new InvalidDataException("Posizione immagine non identificata: "+block.Marker);
            if(block.Pictures.Count is <1 or >2)throw new InvalidDataException("Blocco immagini incompleto.");
            var contents=new List<XElement>[block.Pictures.Count];
            for(int i=0;i<contents.Length;i++)
            {
                var image=block.Pictures[i];string extension=image.Extension==".jpg"?"jpg":"png";
                string contentType=extension=="jpg"?"image/jpeg":"image/png";
                if(image.Bytes.Length==0)throw new InvalidDataException("Immagine vuota: "+image.Name);
                string basename;do{basename="myrtha_"+Guid.NewGuid().ToString("N")+"."+extension;}while(!partNames.Add("word/media/"+basename));
                string relId;do{relId="rIdMyrtha"+Guid.NewGuid().ToString("N");}while(!ids.Add(relId));
                using(var media=zip.CreateEntry("word/media/"+basename,CompressionLevel.NoCompression).Open())media.Write(image.Bytes,0,image.Bytes.Length);
                relRoot.Add(new XElement(Rel+"Relationship",new XAttribute("Id",relId),new XAttribute("Type",R.NamespaceName+"/image"),new XAttribute("Target","media/"+basename)));
                var existing=typeRoot.Elements(Ct+"Default").FirstOrDefault(e=>string.Equals((string?)e.Attribute("Extension"),extension,StringComparison.OrdinalIgnoreCase));
                if(existing==null)typeRoot.AddFirst(new XElement(Ct+"Default",new XAttribute("Extension",extension),new XAttribute("ContentType",contentType)));
                else if((string?)existing.Attribute("ContentType")!=contentType)typeRoot.Add(new XElement(Ct+"Override",new XAttribute("PartName","/word/media/"+basename),new XAttribute("ContentType",contentType)));
                while(!drawingIds.Add(nextId))nextId=checked(nextId+1);
                string name=PictureName(block,i);
                contents[i]=new(){Drawing(image,relId,nextId,name)};if(!string.IsNullOrWhiteSpace(image.Caption))contents[i].Add(Caption(image,block.Font));
                nextId=checked(nextId+1);
            }
            // No marker or hidden text remains. Adjacent image tables are separated by a tiny paragraph,
            // preventing Word from merging two independent tables on reopening.
            if(contents.Length==1)matches[0].ReplaceWith(contents[0]);
            else matches[0].ReplaceWith(Pair(block,contents),new XElement(W+"p",new XElement(W+"pPr",Val("keepNext",0),new XElement(W+"spacing",new XAttribute(W+"before",0),new XAttribute(W+"after",0),new XAttribute(W+"line",20),new XAttribute(W+"lineRule","exact")))));
        }
        Write(zip,DocumentPath,doc);Write(zip,RelPath,rels);Write(zip,TypesPath,types);
    }
    // Before Word opens the package, verify exact extents and actual image bytes. After
    // Word saves, verify the embedded content, without treating harmless rounding as fatal.
    internal static void Verify(string path,IReadOnlyList<Block> blocks,bool exact=false)
    {
        if(blocks.Count==0)return;
        using var zip=ZipFile.OpenRead(path);var doc=Read(zip,DocumentPath);var rels=Read(zip,RelPath);
        var body=doc.Root?.Element(W+"body")??throw new InvalidDataException("Corpo DOCX mancante.");
        var expected=blocks.Select(b=>b.Marker).ToHashSet(StringComparer.Ordinal);
        if(body.Descendants(W+"p").Any(p=>expected.Contains(Text(p))))throw new InvalidDataException("Segnaposto immagine residuo nel DOCX.");
        var embedded=body.Descendants(WP+"inline").Where(x=>x.Descendants(A+"blip").Any(b=>b.Attribute(R+"embed")!=null)).ToList();
        var relationships=rels.Root!.Elements(Rel+"Relationship").ToDictionary(e=>(string)e.Attribute("Id")!,StringComparer.Ordinal);
        var used=new HashSet<XElement>();
        foreach(var block in blocks)
        for(int i=0;i<block.Pictures.Count;i++)
        {
            var image=block.Pictures[i];string name=PictureName(block,i);
            var inline=embedded.FirstOrDefault(e=>!used.Contains(e)&&((string?)e.Element(WP+"docPr")?.Attribute("name")==name||e.Descendants(P+"cNvPr").Any(p=>(string?)p.Attribute("name")==name)));
            // Some Word versions normalize the internal name; the user-facing alt text
            // remains available, with one distinct drawing consumed for each picture.
            if(inline==null&&!exact)inline=embedded.FirstOrDefault(e=>!used.Contains(e)&&(string?)e.Element(WP+"docPr")?.Attribute("descr")==Alt(image));
            if(inline==null)throw new InvalidDataException("Immagine incorporata non identificata: "+image.Name);
            used.Add(inline);
            var blip=inline.Descendants(A+"blip").First(b=>b.Attribute(R+"embed")!=null);
            string id=(string)blip.Attribute(R+"embed")!;
            if(!relationships.TryGetValue(id,out var rel)||(string?)rel.Attribute("TargetMode")=="External"||(string?)rel.Attribute("Type")!=R.NamespaceName+"/image")throw new InvalidDataException("Relazione immagine mancante o esterna: "+id);
            string target=(string?)rel.Attribute("Target")??"";
            if(string.IsNullOrWhiteSpace(target))throw new InvalidDataException("Destinazione immagine mancante: "+id);
            var uri=new Uri(new Uri("http://package/word/document.xml"),target);
            string part=Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            var entry=uri.Host=="package"?zip.GetEntry(part):null;
            if(entry==null||entry.Length==0)throw new InvalidDataException("Immagine incorporata mancante: "+target);
            var frame=inline.Element(WP+"extent")??throw new InvalidDataException("Dimensioni immagine mancanti.");
            long cx=(long?)frame.Attribute("cx")??0,cy=(long?)frame.Attribute("cy")??0;
            if(cx<=0||cy<=0)throw new InvalidDataException("Dimensioni immagine non valide.");
            if(exact)
            {
                var extent=inline.Descendants(P+"spPr").Elements(A+"xfrm").Elements(A+"ext").Single();
                if(cx!=Emu(image.Width)||cy!=Emu(image.Height)||(long?)extent.Attribute("cx")!=cx||(long?)extent.Attribute("cy")!=cy)throw new InvalidDataException("Dimensioni OOXML non corrispondenti: "+image.Name);
                using var media=entry.Open();using var buffer=new MemoryStream();media.CopyTo(buffer);
                if(!buffer.ToArray().SequenceEqual(image.Bytes))throw new InvalidDataException("Contenuto immagine non corrispondente: "+image.Name);
            }
        }
    }
}
