using Microsoft.Maui.Controls.Shapes;
using Personal_Accounting.Models;

namespace Personal_Accounting.Controls;

/// <summary>
/// 分类选择弹层：上面是一级分类的图标网格，选中的一级分类下面内嵌它的二级分类；
/// 底部「显示隐藏分类 / 取消 / 确定」。确认后通过 <see cref="CategorySelected"/> 回传分类 Id。
/// </summary>
public sealed class CategoryPickerSheet : ContentView
{
    private const int Columns = 5;

    private readonly VerticalStackLayout _body;
    private readonly ScrollView _scroll;
    private readonly Label _hiddenToggle;
    private readonly Button _confirmButton;

    private List<Category> _all = new();
    private List<Category> _visible = new();
    private long _ledgerId;
    private long _selectedParentId;
    private long _selectedCategoryId;
    private bool _showHidden;

    /// <summary>点「确定」，参数是选中的分类 Id</summary>
    public event EventHandler<long>? CategorySelected;

    /// <summary>点「取消」或点空白处</summary>
    public event EventHandler? Cancelled;

    public CategoryPickerSheet()
    {
        IsVisible = false;

        _body = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(2, 0, 2, 8) };
        _scroll = new ScrollView
        {
            Content = _body,
            MaximumHeightRequest = 420,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never,
        };

        var title = new Label
        {
            Text = "分类选择",
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = TextPrimary,
            Margin = new Thickness(0, 16, 0, 10),
        };

        _hiddenToggle = new Label
        {
            Text = "显示隐藏分类",
            FontSize = 13,
            VerticalTextAlignment = TextAlignment.Center,
            TextColor = TextSecondary,
        };
        var hiddenTap = new TapGestureRecognizer();
        hiddenTap.Tapped += (_, _) =>
        {
            _showHidden = !_showHidden;
            ApplyHiddenFilter();
            Rebuild();
        };
        _hiddenToggle.GestureRecognizers.Add(hiddenTap);

        var cancelButton = new Button
        {
            Text = "取消",
            FontSize = 15,
            BackgroundColor = Colors.Transparent,
            TextColor = TextSecondary,
            Padding = new Thickness(10, 0),
        };
        cancelButton.Clicked += (_, _) => Close();

        _confirmButton = new Button
        {
            Text = "确定",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            BackgroundColor = Colors.Transparent,
            TextColor = Primary,
            Padding = new Thickness(10, 0),
        };
        _confirmButton.Clicked += (_, _) =>
        {
            var id = _selectedCategoryId;
            Close();
            if (id > 0) CategorySelected?.Invoke(this, id);
        };

        var footer = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto),
            },
            Padding = new Thickness(18, 4, 10, 8),
        };
        footer.Add(_hiddenToggle, 0);
        footer.Add(cancelButton, 1);
        footer.Add(_confirmButton, 2);

        var divider = new BoxView
        {
            HeightRequest = 1,
            Color = Color.FromArgb(Dark ? "#24382F" : "#ECEFED"),
        };

        var card = new Border
        {
            BackgroundColor = Card,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Margin = new Thickness(18, 24),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            Content = new VerticalStackLayout
            {
                Spacing = 0,
                Children = { title, _scroll, divider, footer },
            },
        };

        var dim = new BoxView { Color = Color.FromArgb("#7A000000") };
        var dismissTap = new TapGestureRecognizer();
        dismissTap.Tapped += (_, _) => Close();
        dim.GestureRecognizers.Add(dismissTap);

        // 遮罩只铺在卡片下面：卡片内部的点击不会误触「点空白关闭」
        var root = new Grid();
        root.Add(dim);
        root.Add(card);

        Content = root;
    }

    /// <summary>打开弹层；initialCategoryId 为 0 时默认选第一个一级分类</summary>
    public void Show(IReadOnlyList<Category> all, long ledgerId, long initialCategoryId)
    {
        _all = all.ToList();
        _ledgerId = ledgerId;
        _showHidden = false;
        ApplyHiddenFilter();

        _selectedParentId = 0;
        _selectedCategoryId = 0;

        if (initialCategoryId > 0)
        {
            var current = _all.FirstOrDefault(c => c.Id == initialCategoryId);
            if (current != null)
            {
                _selectedCategoryId = current.Id;
                _selectedParentId = current.ParentId > 0 ? current.ParentId : current.Id;
            }
        }

        if (_selectedParentId == 0 && _visible.Count > 0)
            _selectedParentId = _visible[0].Id;

        UpdateHiddenToggle();
        Rebuild();

        IsVisible = true;
        Opacity = 0;
        _ = this.FadeTo(1, 120, Easing.CubicOut);
    }

    public void Close()
    {
        if (!IsVisible) return;
        IsVisible = false;
        Opacity = 1;
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyHiddenFilter()
    {
        _visible = _showHidden
            ? _all.Where(c => c.ParentId == 0).ToList()
            : _all.Where(c => c.ParentId == 0 && (c.OnlyLedgerId == 0 || c.OnlyLedgerId == _ledgerId)).ToList();
    }

    private void UpdateHiddenToggle()
    {
        var hasHidden = _all.Any(c => c.ParentId == 0 && c.OnlyLedgerId != 0 && c.OnlyLedgerId != _ledgerId);
        _hiddenToggle.Text = _showHidden ? "显示隐藏分类 ✓" : "显示隐藏分类";
        _hiddenToggle.TextColor = _showHidden ? Primary : TextSecondary;
        _hiddenToggle.Opacity = hasHidden ? 1 : 0.45;
    }

    // ---- 渲染 ----

    private void Rebuild()
    {
        _body.Children.Clear();

        var childrenByParent = _all
            .Where(c => c.ParentId != 0)
            .GroupBy(c => c.ParentId)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToList());

        for (var start = 0; start < _visible.Count; start += Columns)
        {
            var rowItems = _visible.Skip(start).Take(Columns).ToList();
            var row = new Grid { ColumnSpacing = 0 };
            for (var c = 0; c < Columns; c++)
                row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            for (var c = 0; c < rowItems.Count; c++)
            {
                var parent = rowItems[c];
                childrenByParent.TryGetValue(parent.Id, out var kids);
                row.Add(BuildParentCell(parent, kids?.Count > 0), c);
            }

            _body.Children.Add(row);

            // 选中一级分类的二级分类，紧跟在这一行下面展开
            if (rowItems.Any(p => p.Id == _selectedParentId) && childrenByParent.TryGetValue(_selectedParentId, out var children)
                && children.Count > 0)
            {
                _body.Children.Add(BuildChildrenPanel(children));
            }
        }

        _confirmButton.IsEnabled = _selectedCategoryId > 0;
        _confirmButton.Opacity = _selectedCategoryId > 0 ? 1 : 0.4;
    }

    private View BuildParentCell(Category parent, bool hasChildren)
    {
        var selected = parent.Id == _selectedParentId;

        var icon = new Label
        {
            Text = string.IsNullOrEmpty(parent.Icon) ? "📄" : parent.Icon,
            FontSize = 19,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };

        var circle = new Border
        {
            WidthRequest = 42,
            HeightRequest = 42,
            HorizontalOptions = LayoutOptions.Center,
            StrokeThickness = selected ? 1.5 : 0,
            Stroke = selected ? Primary : Colors.Transparent,
            BackgroundColor = selected ? PrimarySoft : Sunken,
            StrokeShape = new RoundRectangle { CornerRadius = 21 },
            Content = icon,
        };

        var badge = new Border
        {
            WidthRequest = 14,
            HeightRequest = 14,
            BackgroundColor = Primary,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 7 },
            IsVisible = hasChildren,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 0, 0),
            Content = new Label
            {
                Text = "+",
                FontSize = 9,
                TextColor = Colors.White,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
            },
        };

        var iconHost = new Grid { WidthRequest = 44, HeightRequest = 44 };
        iconHost.Add(circle);
        iconHost.Add(badge);

        var label = new Label
        {
            Text = parent.Name,
            FontSize = 11,
            MaxLines = 1,
            LineBreakMode = LineBreakMode.TailTruncation,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = selected ? Primary : TextPrimary,
        };

        var cell = new VerticalStackLayout
        {
            Spacing = 4,
            Padding = new Thickness(0, 6),
            Children = { iconHost, label },
        };
        cell.HorizontalOptions = LayoutOptions.Fill;

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            _selectedParentId = parent.Id;
            _selectedCategoryId = parent.Id;
            Rebuild();
        };
        cell.GestureRecognizers.Add(tap);
        return cell;
    }

    private View BuildChildrenPanel(List<Category> children)
    {
        var panel = new Border
        {
            BackgroundColor = Sunken,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(4, 6),
            Margin = new Thickness(0, 2, 0, 6),
        };

        var grid = new Grid { ColumnSpacing = 0, RowSpacing = 2 };
        for (var c = 0; c < Columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        var rowCount = (children.Count + Columns - 1) / Columns;
        for (var r = 0; r < rowCount; r++)
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var i = 0; i < children.Count; i++)
            grid.Add(BuildChildCell(children[i]), i % Columns, i / Columns);

        panel.Content = grid;
        return panel;
    }

    private View BuildChildCell(Category child)
    {
        var selected = child.Id == _selectedCategoryId;

        var icon = new Border
        {
            WidthRequest = 34,
            HeightRequest = 34,
            HorizontalOptions = LayoutOptions.Center,
            StrokeThickness = selected ? 1.5 : 0,
            Stroke = selected ? Primary : Colors.Transparent,
            BackgroundColor = selected ? PrimarySoft : Colors.Transparent,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = new Label
            {
                Text = string.IsNullOrEmpty(child.Icon) ? "📄" : child.Icon,
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
            },
        };

        var cell = new VerticalStackLayout
        {
            Spacing = 2,
            Padding = new Thickness(0, 4),
            Children =
            {
                icon,
                new Label
                {
                    Text = child.Name,
                    FontSize = 10.5,
                    MaxLines = 1,
                    LineBreakMode = LineBreakMode.TailTruncation,
                    HorizontalTextAlignment = TextAlignment.Center,
                    TextColor = selected ? Primary : TextSecondary,
                },
            },
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            _selectedCategoryId = child.Id;
            _selectedParentId = child.ParentId;
            Rebuild();
        };
        cell.GestureRecognizers.Add(tap);
        return cell;
    }

    // ---- 主题色 ----

    private static bool Dark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color Primary => Color.FromArgb("#67B39F");
    private static Color PrimarySoft => Color.FromArgb(Dark ? "#1E3A31" : "#E9F6F1");
    private static Color Card => Color.FromArgb(Dark ? "#1B2B25" : "#FFFFFF");
    private static Color Sunken => Color.FromArgb(Dark ? "#152420" : "#F4F7F5");
    private static Color TextPrimary => Color.FromArgb(Dark ? "#EAF2EE" : "#2B2F2D");
    private static Color TextSecondary => Color.FromArgb(Dark ? "#9DB0A8" : "#7C8A84");
}
