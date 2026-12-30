namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Resolves the most specific registered guidance provider for a component and event.
/// </summary>
public sealed class ComponentPopupCatalog
{
    private readonly IReadOnlyList<IComponentPopupProvider> _providers;

    public ComponentPopupCatalog(IEnumerable<IComponentPopupProvider> providers)
    {
        _providers = providers?.ToList() ?? [];
    }

    public IComponentPopupProvider Find(object target, ComponentPopupEvent popupEvent)
    {
        if (target == null)
            return null;

        return _providers
            .Where(provider => provider.CanShowFor(target, popupEvent))
            .OrderByDescending(provider => GetInheritanceDistance(target.GetType(), provider.TargetType))
            .FirstOrDefault();
    }

    private static int GetInheritanceDistance(Type targetType, Type providerTargetType)
    {
        var distance = 0;
        var current = targetType;
        while (current != null)
        {
            if (current == providerTargetType)
                return int.MaxValue - distance;
            current = current.BaseType;
            distance++;
        }
        return providerTargetType.IsAssignableFrom(targetType) ? 0 : int.MinValue;
    }
}
