using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Personal_Accounting.Services;

namespace Personal_Accounting.PageModels;

/// <summary>导入/导出入口条目</summary>
public class TransferEntry
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Route { get; set; } = "";
    public bool ShowSubtitle => !string.IsNullOrEmpty(Subtitle);
}

public partial class ImportExportPageModel : ObservableObject
{
    public ObservableCollection<TransferEntry> ImportRows { get; } = new();
    public ObservableCollection<TransferEntry> ExportRows { get; } = new();

    public ImportExportPageModel()
    {
        ImportRows.Add(new TransferEntry
        {
            Title = "截图导入",
            Subtitle = "截取支付宝微信账单，文字识别导入",
        });
        ImportRows.Add(new TransferEntry
        {
            Title = "Excel/CSV账单导入",
            Subtitle = "导入第三方或模板账单",
            Route = "billimport",
        });
        ImportRows.Add(new TransferEntry
        {
            Title = "已导入管理",
            Subtitle = "可查看或删除每次导入的账单",
        });
        ImportRows.Add(new TransferEntry { Title = "导入教程" });
        ImportRows.Add(new TransferEntry
        {
            Title = "Excel模板下载",
            Subtitle = "下载后按模板填写再导入",
            Route = "template",
        });
        ImportRows.Add(new TransferEntry { Title = "URL Scheme接口" });

        ExportRows.Add(new TransferEntry
        {
            Title = "账单导出",
            Subtitle = "将本地的账单数据导出到Excel",
            Route = "billexport",
        });
        ExportRows.Add(new TransferEntry
        {
            Title = "转账还款导出",
            Subtitle = "将本地的转账还款数据导出到Excel",
        });
        ExportRows.Add(new TransferEntry
        {
            Title = "债务导出",
            Subtitle = "将本地的债务数据导出到Excel",
        });
        ExportRows.Add(new TransferEntry
        {
            Title = "理财导出",
            Subtitle = "将本地的理财数据导出到Excel",
        });
        ExportRows.Add(new TransferEntry
        {
            Title = "精准导出",
            Subtitle = "搜索相关账单，长按并选择账单进行导出",
        });
    }

    public async Task HandleAsync(TransferEntry? entry)
    {
        if (entry == null) return;

        if (entry.Route == "template")
        {
            await BillTransferActions.DownloadTemplateAsync();
            return;
        }

        if (!string.IsNullOrEmpty(entry.Route))
        {
            await Shell.Current.GoToAsync(entry.Route);
            return;
        }

        await CommunityToolkit.Maui.Alerts.Toast.Make($"{entry.Title}功能尚未开放，敬请期待").Show();
    }
}
