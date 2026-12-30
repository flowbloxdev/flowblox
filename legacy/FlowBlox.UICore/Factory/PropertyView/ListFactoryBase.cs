using ListFactoryBaseResources = FlowBlox.UICore.Resources.ClassResources.ListFactoryBase;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Resources;
using MahApps.Metro.IconPacks;
using System.Collections;
using System.Collections.Specialized;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FlowBlox.UICore.Factory.PropertyView
{
    public abstract class ListFactoryBase : WpfPropertyViewControlFactory
    {
        public ListFactoryBase(Window window, PropertyInfo property, object target, bool readOnly)
            : base(window, property, target, readOnly)
        {

        }

        protected object _preselectedInstance;

        public void SetPreselectedInstance(object instance)
        {
            _preselectedInstance = instance;
        }

        protected object ResolvePreselectedInstanceInCurrentTransaction(IList currentList) =>
            Shared.Utilities.PropertyCollectionSelection.Resolve(currentList, _target, _property, _preselectedInstance, _registry);

        protected void UpdateEmptyMessageVisibilityOnCollectionChanged(FrameworkElement emptyMessage, IList list)
        {
            if (list is INotifyCollectionChanged incc)
            {
                var weakEmptyMessage = new WeakReference<FrameworkElement>(emptyMessage);
                var weakList = new WeakReference<IList>(list);
                NotifyCollectionChangedEventHandler handler = (s, e) =>
                {
                    if (!weakEmptyMessage.TryGetTarget(out var emptyMessage) ||
                        !weakList.TryGetTarget(out var list))
                    {
                        return;
                    }
                    UpdateEmptyMessageVisibility(emptyMessage, list);
                };
                incc.CollectionChanged += handler;
            }
        }

        protected void UpdateEmptyMessageVisibility(FrameworkElement frameworkElement, IList list)
        {
            frameworkElement.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        protected FrameworkElement CreateEmptyMessage(IList list)
        {
            var emptyMessage = new ContentControl
            {
                Content = FlowBloxResourceUtil.GetLocalizedString("NoDataAvailable_Text", typeof(ListFactoryBaseResources)),
                Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed,
                Margin = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            emptyMessage.SetResourceReference(FrameworkElement.StyleProperty, "FlowBlox.EmptyState");

            return emptyMessage;
        }
    }
}
