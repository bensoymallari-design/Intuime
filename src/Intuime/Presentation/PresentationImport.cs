using Intuime.Core;

namespace Intuime.Presentation;

public static class PresentationImport
{
    public static async Task AttachAsync(SceneElement element, string assetRoot, string sourcePath)
    {
        if (!Presentations.IsDeck(sourcePath))
            throw new InvalidOperationException("Choose a PowerPoint file, such as .pptx or .ppt.");
        var imported = AssetFiles.Import(assetRoot, sourcePath);
        var absolute = ProjectStore.Resolve(assetRoot, imported);
        var work = Path.Combine(Path.GetTempPath(), "intuime-deck-" + Ids.New());
        Directory.CreateDirectory(work);
        try
        {
            var rendered = await Task.Run(() => RenderExternal(absolute, work));
            if (rendered.Count == 0 && Presentations.IsOpenXml(absolute))
            {
                try
                {
                    rendered = PptxSlideRenderer.Render(absolute, Path.Combine(work, "drawn"));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("Intuime could not open that presentation. " + ex.Message);
                }
            }
            if (rendered.Count == 0)
                throw new InvalidOperationException("That presentation did not produce any slides. Install PowerPoint or LibreOffice, or save the file as .pptx and try again.");
            var slides = new List<string>();
            var stem = Path.GetFileNameWithoutExtension(imported);
            for (var index = 0; index < rendered.Count; index++)
            {
                var named = Path.Combine(work, $"{stem}-slide-{index + 1:000}.png");
                File.Copy(rendered[index], named, true);
                slides.Add(AssetFiles.Import(assetRoot, named));
            }
            element.Source = imported;
            element.Slides = slides;
            element.SlideIndex = 0;
            element.Name = string.IsNullOrWhiteSpace(element.Name)
                || element.Name.StartsWith("Presentation", StringComparison.Ordinal)
                || element.Name.StartsWith("PowerPoint", StringComparison.Ordinal)
                ? stem
                : element.Name;
        }
        finally
        {
            try
            {
                if (Directory.Exists(work))
                    Directory.Delete(work, true);
            }
            catch (Exception)
            {
            }
        }
    }

    private static IReadOnlyList<string> RenderExternal(string deckPath, string work)
    {
        try
        {
            var office = PowerPointExport.TryExport(deckPath, Path.Combine(work, "office"));
            if (office is { Count: > 0 })
                return office;
        }
        catch (Exception)
        {
        }

        if (!PresentationConvert.ToolsAvailable)
            return Array.Empty<string>();
        try
        {
            return PresentationConvert.RenderWithLibreOffice(deckPath, Path.Combine(work, "libre"));
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }
}
