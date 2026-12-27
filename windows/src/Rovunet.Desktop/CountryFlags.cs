using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rovunet.Core;

namespace Rovunet.Desktop;

public sealed partial class MainWindow
{
    // One local image per supported ISO code, shared by WebView2 and WPF.
    // No font dependency, remote lookup or change to profile and filter keys.
    readonly Dictionary<string,BitmapSource?> flagImages = new(StringComparer.Ordinal);

    string CollectionFlagCode(List<Profile> members)
    {
        string filter = CountryFilter17(members[0]);
        if (filter.Length > 0) return CountryTag.Knows(filter) ? filter : "";
        string code = members[0].CountryCode;
        return CountryTag.Knows(code) && members.All(p => p.CountryCode == code) ? code : "";
    }

    Image? FlagImageForCountry(string code)
    {
        if (!CountryTag.Knows(code)) return null;
        code = code.ToLowerInvariant();
        if (!flagImages.TryGetValue(code, out var source))
        {
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "HtmlShell", "country-flags", code + ".png");
                using var input = File.OpenRead(path);
                source = BitmapFrame.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                source.Freeze();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
            {
                // A missing graphic must not prevent the collection from opening.
                source = null;
            }
            flagImages[code] = source;
        }
        if (source is null) return null;
        var image = new Image { Source = source, Width = 21, Height = 14, Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
            Margin = new Thickness(3, 0, 3, 0), IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(image, CountryName(code));
        return image;
    }

    FrameworkElement WithCountryFlag(string code, FrameworkElement content)
    {
        if (FlagImageForCountry(code) is not { } flag) return content;
        var line = new DockPanel { FlowDirection = L.Direction };
        DockPanel.SetDock(flag, Dock.Left);
        line.Children.Add(flag);
        line.Children.Add(content);
        return line;
    }

    // Keep the flag in the header, so the checked marker has its own column.
    sealed class CountryMenuHeader(string code, string label) : ContentControl
    {
        public string Code { get; } = code;
        public override string ToString() => label;
    }
}
