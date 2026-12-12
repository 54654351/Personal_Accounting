using Microsoft.Maui.Controls;

namespace Personal_Accounting.Services;

/// <summary>
/// 外观（页面背景）：默认 / 纯色 / 图片（内置 AI 壁纸或用户上传）。
/// 纯色直接设置 Page.BackgroundColor 本地值；图片用「Grid+Image」垫底包裹页面内容
/// （MAUI 9 的 ImageBrush 不公开）。恢复默认时 ClearValue / 还原原内容。
/// </summary>
public static class AppearanceService
{
    private const string KeyMode = "appearance_mode";   // none / color / image
    private const string KeyValue = "appearance_value"; // #RRGGBB 或 图片标识
    private const string BuiltinPrefix = "builtin:";

    /// <summary>内置 AI 壁纸（Resources/Raw/appearance/*.jpg，MauiAsset）。</summary>
    public static readonly (string Name, string Caption)[] BuiltinWallpapers =
    {
        ("appearance_mint.jpg", "薄荷晨光"),
        ("appearance_dusk.jpg", "暮色山岚"),
        ("appearance_ocean.jpg", "静海微光"),
        ("appearance_bloom.jpg", "花间薄雾"),
    };

    public static string Mode => Preferences.Default.Get(KeyMode, "none");
    public static string Value => Preferences.Default.Get(KeyValue, "");

    /// <summary>外观页判断当前选中项用于高亮。</summary>
    public static bool Is(string mode, string value) => Mode == mode && Value == value;

    public static void SetNone() => Save("none", "");
    public static void SetColor(string hex) => Save("color", hex);

    public static void SetBuiltinImage(string fileName) => Save("image", BuiltinPrefix + fileName);

    /// <summary>把用户选的图片复制到应用私有目录后作为背景；复制失败返回 false。</summary>
    public static bool SetUserImage(string sourcePath)
    {
        try
        {
            var target = Path.Combine(FileSystem.AppDataDirectory, "appearance_custom.jpg");
            File.Copy(sourcePath, target, overwrite: true);
            Save("image", target);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void Save(string mode, string value)
    {
        Preferences.Default.Set(KeyMode, mode);
        Preferences.Default.Set(KeyValue, value);
        ApplyAll();
    }

    /// <summary>遍历所有窗口内的页面应用当前外观（Shell 下各 Tab 页都会被覆盖到）。</summary>
    public static void ApplyAll()
    {
        var app = Application.Current;
        if (app is null) return;
        foreach (var window in app.Windows)
        {
            if (window.Page is null) continue;
            foreach (var node in window.Page.GetVisualTreeDescendants())
                if (node is ContentPage page) ApplyTo(page);
        }
    }

    // 记录被背景图包裹前的原始内容（Element.Properties 在部分版本不可用，改用弱表）
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentPage, View> Originals = new();

    /// <summary>Shell 导航出新页面时调用，保证新页面也带上当前外观。</summary>
    public static void ApplyTo(ContentPage page)
    {
        // 先还原上一次的外观改动，再按当前设置重新应用
        Restore(page);

        var mode = Mode;
        if (mode == "none") return;

        if (mode == "color")
        {
            try
            {
                page.BackgroundColor = Color.FromArgb(Value);
            }
            catch
            {
                page.ClearValue(VisualElement.BackgroundColorProperty);
            }
            return;
        }

        var path = ResolveLocalPath(Value);
        if (path == null) return; // 图片丢失时保持默认底色

        // MAUI 9 的 ImageBrush 不公开，改用「Grid + Image 垫底」包裹页面内容实现背景图
        var image = new Image
        {
            Source = ImageSource.FromStream(() => File.OpenRead(path)),
            Aspect = Aspect.AspectFill,
        };
        var grid = new Grid();
        grid.Children.Add(image);
        if (page.Content is View original)
        {
            Originals.AddOrUpdate(page, original);
            grid.Children.Add(original);
        }
        page.Content = grid;
    }

    private static void Restore(ContentPage page)
    {
        page.ClearValue(VisualElement.BackgroundColorProperty);
        if (Originals.TryGetValue(page, out var original))
        {
            page.Content = original;
            Originals.Remove(page);
        }
    }

    /// <summary>内置壁纸首次使用时从安装包复制到私有目录，之后统一按本地路径读取。外观页预览也用它。</summary>
    public static string? ResolveLocalPath(string value)
    {
        try
        {
            if (value.StartsWith(BuiltinPrefix, StringComparison.Ordinal))
            {
                var name = value[BuiltinPrefix.Length..];
                var target = Path.Combine(FileSystem.AppDataDirectory, name);
                if (!File.Exists(target))
                {
                    using var src = FileSystem.OpenAppPackageFileAsync("appearance/" + name)
                        .GetAwaiter().GetResult();
                    using var dst = File.Create(target);
                    src.CopyTo(dst);
                }
                return target;
            }
            return File.Exists(value) ? value : null;
        }
        catch
        {
            return null;
        }
    }
}
