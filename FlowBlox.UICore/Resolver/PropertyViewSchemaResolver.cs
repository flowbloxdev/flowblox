using PropertyViewSchemaResolverResources = FlowBlox.UICore.Shared.Resources.PropertySchemaTexts;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.ViewModels.PropertyView;

namespace FlowBlox.UICore.Resolver
{
    public class PropertyViewSchemaResolver : IDisposable
    {
        private readonly PropertyControlResolverBase _controlResolver;
        private PropertyControlBindingContext _bindingContext;
        private readonly bool _trackModelChanges;
        private readonly Action<Action> _dispatch;

        public PropertyViewSchemaResolver(PropertyControlResolverBase controlResolver, bool trackModelChanges = true, Action<Action> dispatch = null)
        {
            _controlResolver = controlResolver ?? throw new ArgumentNullException(nameof(controlResolver));
            _trackModelChanges = trackModelChanges;
            _dispatch = dispatch;
        }

        public void Dispose() => _bindingContext?.Dispose();

        public IEnumerable<TabViewModel> ResolveTabs(object target, bool readOnly, object preselectedInstance)
        {
            Dispose();
            var bindingContext = new PropertyControlBindingContext(target, _trackModelChanges, _dispatch);
            _bindingContext = bindingContext;

            var groupAttributes = target.GetType()
                .GetCustomAttributes<FlowBloxUIGroupAttribute>(true)
                .OrderBy(x => x.Order)
                .ToList();
            var hiddenGroupNames = groupAttributes
                .Where(x => x.Hide)
                .Select(x => x.Name)
                .ToHashSet();

            var groupedProperties = target.GetType().GetProperties()
                .Where(property => property.GetCustomAttribute<DisplayAttribute>() != null)
                .GroupBy(property => GetGroupName(property))
                .Where(propertyGroup => !hiddenGroupNames.Contains(propertyGroup.Key))
                .OrderBy(propertyGroup =>
                {
                    var groupAttribute = groupAttributes.FirstOrDefault(x => x.Name == propertyGroup.Key && !x.Hide);
                    return groupAttribute == null ? 0 : groupAttributes.IndexOf(groupAttribute);
                });

            foreach (var propertyGroup in groupedProperties)
            {
                var tabViewModel = new TabViewModel
                {
                    GroupKey = propertyGroup.Key,
                    TabTitle = FlowBloxResourceUtil.GetLocalizedString(propertyGroup.Key)
                        ?? FlowBloxResourceUtil.GetLocalizedString("UnknownGroupTabTitle", typeof(PropertyViewSchemaResolverResources)),
                };

                foreach (var property in propertyGroup.OrderBy(p => p.GetCustomAttribute<DisplayAttribute>().GetOrder() ?? 0))
                {
                    var controlViewModel = _controlResolver.Resolve(property, target, readOnly, preselectedInstance, bindingContext);
                    if (controlViewModel != null)
                        tabViewModel.Controls.Add(controlViewModel);
                }
                yield return tabViewModel;
            }
        }

        private string GetGroupName(PropertyInfo property)
        {
            string groupName = property.GetCustomAttribute<DisplayAttribute>()?.GroupName;
            return string.IsNullOrEmpty(groupName) ? "Global_Groups_Default" : groupName;
        }
    }
}
