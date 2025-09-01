using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace RevitAddIn1.Views.Converters
{
    public class BoolToTextConverter : MarkupExtension, IValueConverter
    {
        public static readonly BoolToTextConverter Instance = new BoolToTextConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
                return boolValue ? "Enabled" : "Disabled";
            return "Unknown";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return Instance;
        }
    }
}