using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Intuime.Presentation;

internal static class PptxSlideRenderer
{
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static IReadOnlyList<string> Render(string deckPath, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        using var zip = ZipFile.OpenRead(deckPath);
        var presentation = ReadXml(zip, "ppt/presentation.xml")
            ?? throw new InvalidOperationException("This PowerPoint file is missing its slide list.");
        var presentationRels = ReadRels(zip, "ppt/_rels/presentation.xml.rels");
        var size = presentation.Root?.Element(P + "sldSz");
        var slideCx = Number(size?.Attribute("cx")?.Value, 12192000);
        var slideCy = Number(size?.Attribute("cy")?.Value, 6858000);
        var width = 1920;
        var height = Math.Max(1, (int)Math.Round(width * slideCy / Math.Max(1, slideCx)));
        var theme = ReadTheme(zip);
        var slides = new List<string>();
        var index = 1;
        foreach (var slideId in presentation.Root?.Element(P + "sldIdLst")?.Elements(P + "sldId") ?? Enumerable.Empty<XElement>())
        {
            var relId = slideId.Attribute(R + "id")?.Value;
            if (string.IsNullOrWhiteSpace(relId) || !presentationRels.TryGetValue(relId, out var target))
                continue;
            var slidePath = Resolve("ppt", target);
            var slide = ReadXml(zip, slidePath);
            if (slide == null)
                continue;
            var slideRels = ReadRels(zip, RelsPath(slidePath));
            var output = Path.Combine(outputDirectory, $"drawn-{index:000}.png");
            DrawSlide(zip, slide, slideRels, slidePath, slideCx, slideCy, width, height, theme, output);
            slides.Add(output);
            index++;
        }
        if (slides.Count == 0)
            throw new InvalidOperationException("This PowerPoint file has no slides Intuime can draw.");
        return slides;
    }

    private static void DrawSlide(
        ZipArchive zip,
        XDocument slide,
        Dictionary<string, string> rels,
        string slidePath,
        double slideCx,
        double slideCy,
        int width,
        int height,
        Theme theme,
        string output)
    {
        var scaleX = width / Math.Max(1, slideCx);
        var scaleY = height / Math.Max(1, slideCy);
        var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.White, new Rect(0, 0, width, height));
            DrawBackground(context, zip, slide.Root, rels, slidePath, width, height, theme);
            var tree = slide.Root?.Element(P + "cSld")?.Element(P + "spTree");
            if (tree != null)
                DrawTree(context, zip, tree, rels, slidePath, scaleX, scaleY, theme, 0, 0, 1, 1);
        }
        bitmap.Save(output);
    }

    private static void DrawBackground(
        DrawingContext context,
        ZipArchive zip,
        XElement? slide,
        Dictionary<string, string> rels,
        string slidePath,
        int width,
        int height,
        Theme theme)
    {
        var bg = slide?.Element(P + "cSld")?.Element(P + "bg");
        var solid = ColorOf(bg?.Descendants(A + "solidFill").FirstOrDefault(), theme);
        if (solid != null)
            context.FillRectangle(new SolidColorBrush(solid.Value), new Rect(0, 0, width, height));
        var embed = bg?.Descendants(A + "blip").FirstOrDefault()?.Attribute(R + "embed")?.Value;
        if (!string.IsNullOrWhiteSpace(embed))
            DrawPicture(context, zip, rels, slidePath, embed, new Rect(0, 0, width, height));
    }

    private static void DrawTree(
        DrawingContext context,
        ZipArchive zip,
        XElement tree,
        Dictionary<string, string> rels,
        string partPath,
        double scaleX,
        double scaleY,
        Theme theme,
        double originX,
        double originY,
        double groupScaleX,
        double groupScaleY)
    {
        foreach (var child in tree.Elements())
        {
            if (child.Name == P + "sp" || child.Name == P + "cxnSp")
                DrawShape(context, child, scaleX, scaleY, theme, originX, originY, groupScaleX, groupScaleY);
            else if (child.Name == P + "pic")
                DrawPic(context, zip, child, rels, partPath, scaleX, scaleY, originX, originY, groupScaleX, groupScaleY);
            else if (child.Name == P + "grpSp")
                DrawGroup(context, zip, child, rels, partPath, scaleX, scaleY, theme, originX, originY, groupScaleX, groupScaleY);
        }
    }

    private static void DrawGroup(
        DrawingContext context,
        ZipArchive zip,
        XElement group,
        Dictionary<string, string> rels,
        string partPath,
        double scaleX,
        double scaleY,
        Theme theme,
        double originX,
        double originY,
        double groupScaleX,
        double groupScaleY)
    {
        var xfrm = group.Element(P + "grpSpPr")?.Element(A + "xfrm");
        var box = BoxOf(xfrm, scaleX, scaleY, originX, originY, groupScaleX, groupScaleY);
        var childOff = xfrm?.Element(A + "chOff");
        var childExt = xfrm?.Element(A + "chExt");
        var chX = Number(childOff?.Attribute("x")?.Value, 0);
        var chY = Number(childOff?.Attribute("y")?.Value, 0);
        var chW = Math.Max(1, Number(childExt?.Attribute("cx")?.Value, 1));
        var chH = Math.Max(1, Number(childExt?.Attribute("cy")?.Value, 1));
        var nextScaleX = box.Width / chW;
        var nextScaleY = box.Height / chH;
        DrawTree(context, zip, group, rels, partPath, nextScaleX, nextScaleY, theme, box.X - chX * nextScaleX, box.Y - chY * nextScaleY, 1, 1);
    }

    private static void DrawShape(
        DrawingContext context,
        XElement shape,
        double scaleX,
        double scaleY,
        Theme theme,
        double originX,
        double originY,
        double groupScaleX,
        double groupScaleY)
    {
        var box = BoxOf(shape.Element(P + "spPr")?.Element(A + "xfrm"), scaleX, scaleY, originX, originY, groupScaleX, groupScaleY);
        if (box.Width < 1 || box.Height < 1)
            return;
        var fill = ColorOf(shape.Element(P + "spPr")?.Element(A + "solidFill"), theme);
        var preset = shape.Element(P + "spPr")?.Element(A + "prstGeom")?.Attribute("prst")?.Value;
        if (fill != null)
        {
            var brush = new SolidColorBrush(fill.Value);
            if (preset is "ellipse")
                context.DrawEllipse(brush, null, box);
            else
                context.FillRectangle(brush, box);
        }
        DrawText(context, shape.Element(P + "txBody"), box, theme, Math.Min(scaleX, scaleY));
    }

    private static void DrawPic(
        DrawingContext context,
        ZipArchive zip,
        XElement picture,
        Dictionary<string, string> rels,
        string partPath,
        double scaleX,
        double scaleY,
        double originX,
        double originY,
        double groupScaleX,
        double groupScaleY)
    {
        var box = BoxOf(picture.Element(P + "spPr")?.Element(A + "xfrm"), scaleX, scaleY, originX, originY, groupScaleX, groupScaleY);
        var embed = picture.Descendants(A + "blip").FirstOrDefault()?.Attribute(R + "embed")?.Value;
        if (!string.IsNullOrWhiteSpace(embed))
            DrawPicture(context, zip, rels, partPath, embed, box);
    }

    private static void DrawPicture(
        DrawingContext context,
        ZipArchive zip,
        Dictionary<string, string> rels,
        string partPath,
        string embed,
        Rect box)
    {
        if (!rels.TryGetValue(embed, out var target))
            return;
        var path = Resolve(FolderOf(partPath), target);
        var entry = zip.GetEntry(path);
        if (entry == null)
            return;
        try
        {
            using var stream = entry.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            memory.Position = 0;
            using var bitmap = new Bitmap(memory);
            context.DrawImage(bitmap, box);
        }
        catch (Exception)
        {
        }
    }

    private static void DrawText(DrawingContext context, XElement? body, Rect box, Theme theme, double scale)
    {
        if (body == null)
            return;
        var y = box.Y + 8;
        foreach (var paragraph in body.Elements(A + "p"))
        {
            var runs = paragraph.Elements(A + "r").ToList();
            var text = string.Concat(runs.Select(run => run.Element(A + "t")?.Value ?? ""));
            if (string.IsNullOrWhiteSpace(text))
            {
                y += 12;
                continue;
            }
            var props = runs.Select(run => run.Element(A + "rPr")).FirstOrDefault(item => item != null)
                ?? paragraph.Element(A + "pPr")?.Element(A + "defRPr");
            var sizeHundredths = Number(props?.Attribute("sz")?.Value, 1800);
            var pixelsPerInch = Math.Max(48, scale * 914400);
            var fontSize = Math.Max(10, sizeHundredths / 100.0 * pixelsPerInch / 72.0);
            var bold = props?.Attribute("b")?.Value is "1" or "true";
            var italic = props?.Attribute("i")?.Value is "1" or "true";
            var color = ColorOf(props?.Element(A + "solidFill"), theme) ?? Colors.Black;
            var align = paragraph.Element(A + "pPr")?.Attribute("algn")?.Value switch
            {
                "ctr" => TextAlignment.Center,
                "r" => TextAlignment.Right,
                _ => TextAlignment.Left
            };
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, italic ? FontStyle.Italic : FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal),
                fontSize,
                new SolidColorBrush(color))
            {
                MaxTextWidth = Math.Max(8, box.Width - 16),
                TextAlignment = align
            };
            context.DrawText(formatted, new Point(box.X + 8, y));
            y += formatted.Height + 4;
            if (y > box.Bottom)
                break;
        }
    }

    private static Rect BoxOf(XElement? xfrm, double scaleX, double scaleY, double originX, double originY, double groupScaleX, double groupScaleY)
    {
        var off = xfrm?.Element(A + "off");
        var ext = xfrm?.Element(A + "ext");
        var x = originX + Number(off?.Attribute("x")?.Value, 0) * scaleX * groupScaleX;
        var y = originY + Number(off?.Attribute("y")?.Value, 0) * scaleY * groupScaleY;
        var w = Number(ext?.Attribute("cx")?.Value, 0) * scaleX * groupScaleX;
        var h = Number(ext?.Attribute("cy")?.Value, 0) * scaleY * groupScaleY;
        return new Rect(x, y, Math.Max(0, w), Math.Max(0, h));
    }

    private static Color? ColorOf(XElement? fill, Theme theme)
    {
        if (fill == null)
            return null;
        var srgb = fill.Descendants(A + "srgbClr").FirstOrDefault()?.Attribute("val")?.Value;
        if (!string.IsNullOrWhiteSpace(srgb) && srgb.Length >= 6)
            return Color.Parse("#" + srgb[..6]);
        var scheme = fill.Descendants(A + "schemeClr").FirstOrDefault()?.Attribute("val")?.Value;
        if (!string.IsNullOrWhiteSpace(scheme) && theme.Colors.TryGetValue(scheme, out var mapped))
            return mapped;
        var sys = fill.Descendants(A + "sysClr").FirstOrDefault()?.Attribute("lastClr")?.Value;
        if (!string.IsNullOrWhiteSpace(sys) && sys.Length >= 6)
            return Color.Parse("#" + sys[..6]);
        return null;
    }

    private static Theme ReadTheme(ZipArchive zip)
    {
        var theme = new Theme();
        var xml = ReadXml(zip, "ppt/theme/theme1.xml");
        var scheme = xml?.Root?.Element(A + "themeElements")?.Element(A + "clrScheme");
        if (scheme == null)
            return theme;
        foreach (var color in scheme.Elements())
        {
            var parsed = ColorOf(color, theme);
            if (parsed != null)
                theme.Colors[color.Name.LocalName] = parsed.Value;
        }
        if (theme.Colors.TryGetValue("lt1", out var lt1))
            theme.Colors["bg1"] = lt1;
        if (theme.Colors.TryGetValue("dk1", out var dk1))
            theme.Colors["tx1"] = dk1;
        return theme;
    }

    private static XDocument? ReadXml(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path.Replace('\\', '/'));
        if (entry == null)
            return null;
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    private static Dictionary<string, string> ReadRels(ZipArchive zip, string path)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var xml = ReadXml(zip, path);
        if (xml?.Root == null)
            return map;
        foreach (var rel in xml.Root.Elements(Rel + "Relationship"))
        {
            var id = rel.Attribute("Id")?.Value;
            var target = rel.Attribute("Target")?.Value;
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(target))
                map[id] = target;
        }
        return map;
    }

    private static string RelsPath(string partPath)
    {
        var folder = FolderOf(partPath);
        var name = Path.GetFileName(partPath);
        return string.IsNullOrEmpty(folder) ? "_rels/" + name + ".rels" : folder + "/_rels/" + name + ".rels";
    }

    private static string FolderOf(string partPath)
    {
        var slash = partPath.Replace('\\', '/').LastIndexOf('/');
        return slash < 0 ? "" : partPath[..slash];
    }

    private static string Resolve(string folder, string target)
    {
        var combined = target.StartsWith('/')
            ? target.TrimStart('/')
            : (string.IsNullOrEmpty(folder) ? target : folder + "/" + target);
        var parts = new List<string>();
        foreach (var part in combined.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
                continue;
            if (part == "..")
            {
                if (parts.Count > 0)
                    parts.RemoveAt(parts.Count - 1);
                continue;
            }
            parts.Add(part);
        }
        return string.Join('/', parts);
    }

    private static double Number(string? value, double fallback) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;

    private sealed class Theme
    {
        public Dictionary<string, Color> Colors { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
