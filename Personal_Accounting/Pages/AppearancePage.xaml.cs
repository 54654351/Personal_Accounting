using Microsoft.Maui.Controls.Shapes;
using Personal_Accounting.Services;

namespace Personal_Accounting.Pages;

/// <summary>
/// 外观页：纯色背景 / 内置 AI 壁纸 / 上传图片 / 恢复默认。
/// 选择即时生效（AppearanceService 给全部页面换 Background），并高亮当前选中项。
/// </summary>
public partial class AppearancePage : ContentPage
{
    // 12 种纯色（浅深各半，作页面底色用，卡片仍保持自身底色）
    private static readonly (string Name, string Hex)[] SolidColors =
    {
        ("雾绿", "#E7F1E9"), ("天青", "#E2EEF6"), ("米黄", "#FAF3E3"), ("粉樱", "#F8E9EE"),
        ("藕荷", "#EDE7F6"), ("烟灰", "#ECECEC"), ("莫兰迪", "#CBD4C9"), ("活力橙", "#F3E2CB"),
        ("深海", "#16324F"), ("墨黑", "#20212A"), ("酒红", "#5C2A35"), ("松绿", "#1F3D2B"),
    };

    private const string PrimaryHex = "#67B39F";

    // 图片选择器过滤（与账单导入页同样的写法）
    private static readonly FilePickerFileType ImageTypes = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        { DevicePlatform.Android, new[] { "image/*" } },
        { DevicePlatform.WinUI, new[] { ".jpg", ".jpeg", ".png", ".webp" } },
    });

    public AppearancePage()
    {
        InitializeComponent();
        Build();
    }

    private void Build()
    {
        Body.Children.Clear();
        Body.Children.Add(Section("纯色"));
        Body.Children.Add(BuildColors());
        Body.Children.Add(Section("壁纸"));
        Body.Children.Add(BuildWallpapers());
    }

    private static Label Section(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb(PrimaryHex),
        Margin = new Thickness(2, 4, 0, 0),
    };

    private View BuildColors()
    {
        var grid = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var (name, hex) in SolidColors)
        {
            var selected = AppearanceService.Is("color", hex);
            var swatch = new Border
            {
                WidthRequest = 52,
                HeightRequest = 52,
                Stroke = selected ? Color.FromArgb(PrimaryHex) : Colors.Transparent,
                StrokeThickness = selected ? 3 : 0,
                BackgroundColor = Color.FromArgb(hex),
                StrokeShape = new RoundRectangle { CornerRadius = 26 },
                Margin = new Thickness(0, 0, 14, 12),
            };
            var tap = new TapGestureRecognizer();
            var captured = hex;
            tap.Tapped += async (_, _) =>
            {
                AppearanceService.SetColor(captured);
                Build();
                await Toast($"已应用纯色「{NameOf(captured)}」");
            };
            swatch.GestureRecognizers.Add(tap);

            grid.Children.Add(new VerticalStackLayout
            {
                Spacing = 3,
                Children =
                {
                    swatch,
                    new Label
                    {
                        Text = name,
                        FontSize = 11,
                        HorizontalTextAlignment = TextAlignment.Center,
                        WidthRequest = 52,
                        TextColor = Themed("TextSecondary", "TextSecondaryDark"),
                    },
                },
            });
        }
        return grid;
    }

    private View BuildWallpapers()
    {
        var grid = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };

        // 恢复默认
        grid.Children.Add(WallTile("默认", null, AppearanceService.Mode == "none", () =>
        {
            AppearanceService.SetNone();
            Build();
            return Task.CompletedTask;
        }));

        // 内置 AI 壁纸
        foreach (var (file, caption) in AppearanceService.BuiltinWallpapers)
        {
            var selected = AppearanceService.Is("image", "builtin:" + file);
            var captured = file;
            grid.Children.Add(WallTile(caption, file, selected, () =>
            {
                AppearanceService.SetBuiltinImage(captured);
                Build();
                return Task.CompletedTask;
            }));
        }

        // 上传图片
        grid.Children.Add(WallTile("上传图片", null, false, async () =>
        {
            try
            {
                var file = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "选择背景图片",
                    FileTypes = ImageTypes,
                });
                if (file?.FullPath is not { Length: > 0 } fullPath) return;
                if (!AppearanceService.SetUserImage(fullPath))
                {
                    await Toast("图片读取失败，请换一张试试");
                    return;
                }
                Build();
                await Toast("已应用上传的图片");
            }
            catch (Exception ex)
            {
                await Toast("选择图片失败：" + ex.Message);
            }
        }, plusGlyph: true));

        return grid;
    }

    /// <summary>壁纸方块：有文件则显示缩略图，否则显示文字占位（默认 / 上传）。</summary>
    private View WallTile(string caption, string? builtinFile, bool selected, Func<Task> onPick, bool plusGlyph = false)
    {
        View content;
        var path = builtinFile != null ? AppearanceService.ResolveLocalPath("builtin:" + builtinFile) : null;
        if (path != null)
        {
            content = new Image
            {
                Source = ImageSource.FromStream(() => File.OpenRead(path)),
                Aspect = Aspect.AspectFill,
            };
        }
        else
        {
            content = new Label
            {
                Text = plusGlyph ? "+" : caption,
                FontSize = plusGlyph ? 26 : 13,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                TextColor = Themed("TextSecondary", "TextSecondaryDark"),
            };
        }

        var tile = new Border
        {
            WidthRequest = 72,
            HeightRequest = 120,
            Stroke = selected ? Color.FromArgb(PrimaryHex) : Themed("Divider", "DividerDark"),
            StrokeThickness = selected ? 3 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            BackgroundColor = Themed("CardBg", "CardBgDark"),
            Margin = new Thickness(0, 0, 12, 12),
            Content = content,
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await onPick();
        tile.GestureRecognizers.Add(tap);

        return new VerticalStackLayout
        {
            Spacing = 3,
            Children =
            {
                tile,
                new Label
                {
                    Text = caption,
                    FontSize = 11,
                    HorizontalTextAlignment = TextAlignment.Center,
                    WidthRequest = 72,
                    TextColor = Themed("TextSecondary", "TextSecondaryDark"),
                },
            },
        };
    }

    private static string NameOf(string hex) =>
        SolidColors.FirstOrDefault(c => c.Hex == hex).Name ?? hex;

    /// <summary>按当前生效主题取资源颜色（代码构建的 UI 无法用 AppThemeBinding）。</summary>
    private static Color Themed(string lightKey, string darkKey)
    {
        var app = Application.Current!;
        var theme = app.UserAppTheme != AppTheme.Unspecified ? app.UserAppTheme : app.RequestedTheme;
        var key = theme == AppTheme.Dark ? darkKey : lightKey;
        return app.Resources.TryGetValue(key, out var value) && value is Color color ? color : Colors.Gray;
    }

    private async Task Toast(string text) => await UiFeedback.ToastAsync(text);

    private async void OnCloseTapped(object sender, TappedEventArgs e) =>
        await Shell.Current.GoToAsync("..", animate: false);
}
