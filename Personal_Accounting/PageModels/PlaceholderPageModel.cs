using CommunityToolkit.Mvvm.ComponentModel;

namespace Personal_Accounting.PageModels;

public partial class PlaceholderPageModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] private string title = "功能建设中";
    [ObservableProperty] private string description = "这个功能会在后续版本上线，敬请期待。";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("title", out var title) && !string.IsNullOrWhiteSpace(title?.ToString()))
            Title = Uri.UnescapeDataString(title.ToString()!);
        if (query.TryGetValue("desc", out var desc) && !string.IsNullOrWhiteSpace(desc?.ToString()))
            Description = Uri.UnescapeDataString(desc.ToString()!);
    }
}

public class AboutPageModel : ObservableObject
{
}
