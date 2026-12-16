using CsvHelper;
using CsvHelper.Configuration;
using System.Data;
using System.Globalization;
using System.Text;
using FlowBlox.Core.Exceptions;

namespace FlowBlox.Core.Util
{
    public class DataTableConverter
    {
        private string _cellSeparator;
        private Encoding _encoding;

        static DataTableConverter()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        private string ReplaceSpecialCharacters(string cellSeparator)
        {
            return cellSeparator?
                .Replace("\\t", "\t")
                .Replace("\\r", "\r")
                .Replace("\\n", "\n");
        }

        public DataTableConverter(string cellSeparator, Encoding encoding)
        {
            _cellSeparator = ReplaceSpecialCharacters(cellSeparator);
            _encoding = encoding;
        }

        public DataTable GetDataTableFromCsv(Stream memoryStream, bool hasHeader)
        {
            return GetDataTableFromCsv(memoryStream, hasHeader, headerIndex: 0);
        }

        public DataTable GetDataTableFromCsv(
            Stream memoryStream,
            bool hasHeader,
            int headerIndex,
            Action<int> reportLeadingEmptyRows = null)
        {
            if (hasHeader && headerIndex < 0)
                throw new TableHeaderException(headerIndex, "The header index must not be negative.");

            DataTable dt = new DataTable();

            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = _cellSeparator,
                HasHeaderRecord = hasHeader,
                IgnoreBlankLines = !hasHeader,
                BadDataFound = null,
                MissingFieldFound = null
            };

            using (var reader = new StreamReader(memoryStream, _encoding))
            using (var csv = new CsvReader(reader, config))
            {
                if (hasHeader)
                {
                    LoadDataWithHeader(csv, dt, headerIndex, reportLeadingEmptyRows);
                }
                else
                {
                    LoadDataWithoutHeader(csv, dt);
                }
            }

            return dt;
        }

        private static void LoadDataWithHeader(
            CsvReader csv,
            DataTable dt,
            int headerIndex,
            Action<int> reportLeadingEmptyRows)
        {
            bool isHeaderLoaded = false;
            int columnCount = 0;
            var rowIndex = -1;
            var leadingEmptyRows = 0;
            var foundContent = false;
            var emptyHeader = false;

            while (csv.Read())
            {
                rowIndex++;
                if (ShouldSkipHeaderRow(
                    csv,
                    rowIndex,
                    headerIndex,
                    reportLeadingEmptyRows,
                    ref foundContent,
                    ref leadingEmptyRows,
                    ref emptyHeader))
                    continue;

                if (!isHeaderLoaded)
                {
                    csv.ReadHeader();
                    var header = csv.HeaderRecord;
                    columnCount = header.Length;
                    foreach (var headerName in header)
                    {
                        dt.Columns.Add(headerName);
                    }
                    isHeaderLoaded = true;
                }
                else
                {
                    if (csv.Parser.Count == columnCount)
                    {
                        var row = dt.NewRow();
                        for (int i = 0; i < columnCount; i++)
                        {
                            row[i] = csv.GetField(i);
                        }
                        dt.Rows.Add(row);
                    }
                }
            }

            if (!isHeaderLoaded)
            {
                var reason = emptyHeader
                    ? "The selected header row is empty."
                    : "The selected header row does not exist.";
                throw new TableHeaderException(headerIndex, reason);
            }
        }

        private static bool ShouldSkipHeaderRow(
            CsvReader csv,
            int rowIndex,
            int headerIndex,
            Action<int> reportLeadingEmptyRows,
            ref bool foundContent,
            ref int leadingEmptyRows,
            ref bool emptyHeader)
        {
            if (!foundContent || rowIndex == headerIndex)
            {
                InspectHeaderRow(
                    csv,
                    rowIndex == headerIndex,
                    reportLeadingEmptyRows,
                    ref foundContent,
                    ref leadingEmptyRows,
                    ref emptyHeader);
            }

            if (emptyHeader)
            {
                if (foundContent)
                    throw new TableHeaderException(headerIndex, "The selected header row is empty.");

                return true;
            }

            return rowIndex < headerIndex;
        }

        private static void InspectHeaderRow(
            CsvReader csv,
            bool isHeaderRow,
            Action<int> reportLeadingEmptyRows,
            ref bool foundContent,
            ref int leadingEmptyRows,
            ref bool emptyHeader)
        {
            var emptyRow = Enumerable.Range(0, csv.Parser.Count)
                .All(column => string.IsNullOrWhiteSpace(csv.GetField(column)));
            if (!foundContent)
            {
                if (emptyRow)
                {
                    leadingEmptyRows++;
                }
                else
                {
                    foundContent = true;
                    if (leadingEmptyRows > 0)
                        reportLeadingEmptyRows?.Invoke(leadingEmptyRows);
                }
            }

            if (isHeaderRow)
                emptyHeader = emptyRow;
        }

        private static void LoadDataWithoutHeader(CsvReader csv, DataTable dt)
        {
            if (csv.Read())
            {
                // Create columns from the first row
                for (int i = 0; i < csv.Parser.Count; i++)
                {
                    dt.Columns.Add("Column" + i);
                }

                // Add first row to data table
                var row = dt.NewRow();
                for (int i = 0; i < csv.Parser.Count; i++)
                {
                    row[i] = csv.GetField(i);
                }
                dt.Rows.Add(row);
            }

            while (csv.Read())
            {
                var row = dt.NewRow();
                for (int i = 0; i < csv.Parser.Count; i++)
                {
                    row[i] = csv.GetField(i);
                }
                dt.Rows.Add(row);
            }
        }

        public void DataTableToCsv(Stream memoryStream, DataTable dataTable)
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = _cellSeparator,
                Encoding = _encoding
            };

            using (var writer = new StreamWriter(memoryStream, _encoding))
            {
                WriteDataTableToStream(writer, dataTable, config);
            }
        }

        private static void WriteDataTableToStream(TextWriter writer, DataTable dataTable, CsvConfiguration config)
        {
            using (var csv = new CsvWriter(writer, config))
            {
                // Header
                foreach (DataColumn column in dataTable.Columns)
                {
                    csv.WriteField(column.ColumnName);
                }
                csv.NextRecord();

                // Rows
                foreach (DataRow row in dataTable.Rows)
                {
                    for (var i = 0; i < dataTable.Columns.Count; i++)
                    {
                        csv.WriteField(row[i]);
                    }
                    csv.NextRecord();
                }
            }
        }
    }
}
