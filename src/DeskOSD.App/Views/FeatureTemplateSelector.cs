using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DeskOSD.App.ViewModels;
using DeskOSD.Core.Models;

namespace DeskOSD.App.Views;

public sealed class FeatureTemplateSelector : DataTemplateSelector
{
    public DataTemplate? ContinuousTemplate { get; set; }
    public DataTemplate? NonContinuousTemplate { get; set; }
    public DataTemplate? FallbackNumericTemplate { get; set; }
    public DataTemplate? WriteOnlyTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        if (item is not VcpFeatureViewModel feature)
        {
            return base.SelectTemplate(item, container);
        }

        return feature.ControlKind switch
        {
            VcpControlKind.Continuous => ContinuousTemplate,
            VcpControlKind.NonContinuous => NonContinuousTemplate,
            VcpControlKind.FallbackNumeric => FallbackNumericTemplate,
            VcpControlKind.WriteOnly => WriteOnlyTemplate,
            _ => ContinuousTemplate
        };
    }
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        return flag ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;
}
