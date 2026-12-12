using Microsoft.Extensions.DependencyInjection;

namespace Personal_Accounting.Services;

/// <summary>
/// 可复用页面实例的路由工厂。
/// Shell 默认每次导航都新建页面：XAML 重新解析、列表控件全部重建，
/// 「分类管理」「更多设置」这种控件较多的页面因此每次点击都要几百毫秒。
/// 这里把上一次创建、且已经退出导航栈的页面直接还给 Shell，第二次起几乎零成本。
/// </summary>
public sealed class CachedRouteFactory<TPage> : RouteFactory where TPage : Page
{
    private readonly IServiceProvider _services;
    private TPage? _cached;

    public CachedRouteFactory(IServiceProvider services) => _services = services;

    public override Element GetOrCreate() => GetOrCreate(_services);

    public override Element GetOrCreate(IServiceProvider services)
    {
        if (_cached is { } page)
        {
            var stack = Shell.Current?.Navigation?.NavigationStack;
            var inStack = stack?.Contains(page) ?? false;
            PerfTrace.Log($"{typeof(TPage).Name} 复用检查 handler={(page.Handler is not null)} parent={page.Parent?.GetType().Name ?? "null"} inStack={inStack}");
            if (CanReuse(page, inStack))
            {
                PerfTrace.Log($"{typeof(TPage).Name} 复用缓存页面");
                return page;
            }
        }

        // 页面还在导航栈里（例如连点两次）就再建一个，避免同一个实例被压两次
        _cached = services.GetRequiredService<TPage>();
        PerfTrace.Log($"{typeof(TPage).Name} 新建页面");
        return _cached;
    }

    private static bool CanReuse(Page page, bool inStack)
    {
        // 实测：页面弹出后 Handler 会被断开；此时若复用（不再重建页面），
        // 重新推入后平台视图不会恢复，界面仍停留在上一页。
        // 因此必须要求 Handler 非空，只复用“仍保有平台视图、且已从栈/父级摘除”的实例。
        if (page.Handler is null || page.Parent is not null) return false;
        return !inStack;
    }
}
