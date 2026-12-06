using System;
using System.Windows;
using System.Windows.Controls;

namespace FACTOVA_MessageLogViewer.Helpers
{
    internal static class MonitoringDataGridLayout
    {
        public static void Apply(DataGrid dataGrid)
        {
            if (dataGrid == null)
            {
                return;
            }

            ScrollViewer.SetHorizontalScrollBarVisibility(dataGrid, ScrollBarVisibility.Disabled);
            ScrollViewer.SetCanContentScroll(dataGrid, true);

            foreach (var column in dataGrid.Columns)
            {
                var starWeight = GetStarWeight(column.Width);
                column.Width = new DataGridLength(starWeight, DataGridLengthUnitType.Star);
                column.MinWidth = 36;
                column.CanUserResize = false;

                if (column is DataGridTextColumn textColumn)
                {
                    var elementStyle = textColumn.ElementStyle != null
                        ? new Style(typeof(TextBlock), textColumn.ElementStyle)
                        : new Style(typeof(TextBlock));

                    elementStyle.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
                    elementStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.None));
                    elementStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Top));
                    textColumn.ElementStyle = elementStyle;
                }
            }

            var rowStyle = dataGrid.RowStyle != null
                ? new Style(typeof(DataGridRow), dataGrid.RowStyle)
                : new Style(typeof(DataGridRow));
            rowStyle.Setters.Add(new Setter(DataGridRow.MinHeightProperty, 30d));
            dataGrid.RowStyle = rowStyle;
        }

        private static double GetStarWeight(DataGridLength width)
        {
            if (width.IsStar)
            {
                return Math.Max(width.Value, 0.6);
            }

            if (width.IsAuto || width.Value <= 0 || double.IsNaN(width.Value))
            {
                return 1.2;
            }

            return Math.Max(width.Value / 80d, 0.6);
        }
    }
}
