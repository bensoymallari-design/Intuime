namespace Intuime.Core;

public static class Presentations
{
    public static bool IsDeck(string? path)
    {
        var extension = Path.GetExtension(path ?? "").ToLowerInvariant();
        return extension is ".ppt" or ".pptx" or ".pptm";
    }

    public static bool IsOpenXml(string? path)
    {
        var extension = Path.GetExtension(path ?? "").ToLowerInvariant();
        return extension is ".pptx" or ".pptm";
    }

    public static int Count(SceneElement element) => element.Slides?.Count ?? 0;

    public static int ClampIndex(SceneElement element)
    {
        var count = Count(element);
        if (count <= 0)
        {
            element.SlideIndex = 0;
            return 0;
        }
        element.SlideIndex = Math.Clamp(element.SlideIndex, 0, count - 1);
        return element.SlideIndex;
    }

    public static string CurrentSlide(SceneElement element)
    {
        var count = Count(element);
        if (count <= 0)
            return "";
        return element.Slides[ClampIndex(element)] ?? "";
    }

    public static string Caption(SceneElement element)
    {
        var count = Count(element);
        if (count <= 0)
            return "No slides yet";
        return $"{ClampIndex(element) + 1} / {count}";
    }

    public static bool Step(SceneElement element, int delta)
    {
        var count = Count(element);
        if (count <= 0 || delta == 0)
            return false;
        var next = Math.Clamp(ClampIndex(element) + delta, 0, count - 1);
        if (next == element.SlideIndex)
            return false;
        element.SlideIndex = next;
        return true;
    }

    public static int KeyDelta(string key) => key switch
    {
        "Right" or "PageDown" => 1,
        "Left" or "PageUp" => -1,
        _ => 0
    };

    public static SceneElement? Frontmost(Scene? scene)
    {
        if (scene == null)
            return null;
        return scene.Elements
            .Where(element => element.Kind == ElementKind.Presentation && element.IsVisible && Count(element) > 0)
            .OrderByDescending(element => element.Z)
            .FirstOrDefault();
    }
}
