using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Intuime.Presentation;

internal static class PowerPointExport
{
    public static IReadOnlyList<string>? TryExport(string deckPath, string outputDirectory)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        return ExportOnWindows(deckPath, outputDirectory);
    }

    [SupportedOSPlatform("windows")]
    private static IReadOnlyList<string>? ExportOnWindows(string deckPath, string outputDirectory)
    {
        var type = Type.GetTypeFromProgID("PowerPoint.Application");
        if (type == null)
            return null;
        return RunSta(() => Export(type, deckPath, outputDirectory));
    }

    private static IReadOnlyList<string> Export(Type type, string deckPath, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        object? app = null;
        object? presentations = null;
        object? presentation = null;
        try
        {
            app = Activator.CreateInstance(type);
            if (app == null)
                throw new InvalidOperationException("PowerPoint could not start.");
            TrySet(app, "Visible", 0);
            presentations = Get(app, "Presentations");
            presentation = Invoke(presentations!, "Open", Path.GetFullPath(deckPath), true, false, false);
            var width = 1920;
            var height = 1080;
            try
            {
                var page = Get(presentation!, "PageSetup");
                var slideWidth = Convert.ToDouble(Get(page!, "SlideWidth"));
                var slideHeight = Convert.ToDouble(Get(page!, "SlideHeight"));
                if (slideWidth > 1 && slideHeight > 1)
                {
                    width = 1920;
                    height = Math.Max(1, (int)Math.Round(1920 * slideHeight / slideWidth));
                }
                Release(page);
            }
            catch (Exception)
            {
            }
            Invoke(presentation!, "Export", outputDirectory, "PNG", width, height);
            Invoke(presentation!, "Close");
            presentation = null;
            var slides = Directory.GetFiles(outputDirectory, "*.png")
                .Concat(Directory.GetFiles(outputDirectory, "*.PNG"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(SlideOrder)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (slides.Count == 0)
                throw new InvalidOperationException("PowerPoint did not export any slides.");
            return slides;
        }
        finally
        {
            try { if (presentation != null) Invoke(presentation, "Close"); } catch (Exception) { }
            try { if (app != null) Invoke(app, "Quit"); } catch (Exception) { }
            Release(presentation);
            Release(presentations);
            Release(app);
        }
    }

    [SupportedOSPlatform("windows")]
    private static T RunSta<T>(Func<T> work)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            return work();
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = work(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
            throw error;
        return result;
    }

    private static object? Get(object target, string name) =>
        target.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, target, null);

    private static void TrySet(object target, string name, object value)
    {
        try
        {
            target.GetType().InvokeMember(name, System.Reflection.BindingFlags.SetProperty, null, target, new[] { value });
        }
        catch (Exception)
        {
        }
    }

    private static object? Invoke(object target, string name, params object[] args) =>
        target.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, target, args);

    private static void Release(object? value)
    {
        if (!OperatingSystem.IsWindows() || value == null || !Marshal.IsComObject(value))
            return;
        Marshal.FinalReleaseComObject(value);
    }

    private static int SlideOrder(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var digits = new string(name.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out var number) ? number : int.MaxValue;
    }
}
