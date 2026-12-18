using FlowBlox.Core.Models.Components;
﻿using FlowBlox.Core.Models.FlowBlocks.Additions;
using System.Globalization;
using System.Windows.Data;

namespace FlowBlox.UICore.Converters
{
    public class FlowBlockOutDatasetToValueConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not FlowBlockOutDataset dataset || dataset.FieldValueMappings == null)
                return null;

            var mapping = parameter switch
            {
                FieldElement field => dataset.FieldValueMappings.FirstOrDefault(entry => ReferenceEquals(entry.Field, field)),
                string fieldName => dataset.FieldValueMappings.FirstOrDefault(entry => entry.Field.Name == fieldName),
                _ => null
            };

            return mapping?.Value?
                .Replace("\r\n", " ")
                .Replace("\n", " ");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
