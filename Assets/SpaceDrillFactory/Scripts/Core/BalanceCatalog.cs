using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace SpaceDrill.Core
{
    public sealed class BalanceCatalog
    {
        const string Header = "profile,key,value,unit,constraint,source,status";

        public string Profile { get; }
        public IReadOnlyDictionary<string, BalanceEntry> Entries { get; }
        public BalanceEntry this[string key] => Entries[key];

        BalanceCatalog(string profile, Dictionary<string, BalanceEntry> entries)
        {
            Profile = profile;
            Entries = new ReadOnlyDictionary<string, BalanceEntry>(entries);
        }

        public static BalanceCatalog Parse(string csv)
        {
            if (csv == null) throw new ArgumentNullException(nameof(csv));

            int offset = csv.Length > 0 && csv[0] == '\uFEFF' ? 1 : 0;
            var header = ReadRecord(csv, ref offset, 1);
            if (header.Count != 7 || string.Join(",", header) != Header)
                throw new FormatException("Expected CSV header: " + Header);

            var entries = new Dictionary<string, BalanceEntry>(StringComparer.Ordinal);
            string profile = null;
            for (int record = 2; offset < csv.Length; record++)
            {
                var fields = ReadRecord(csv, ref offset, record);
                if (fields.Count != 7 || fields.Exists(string.IsNullOrWhiteSpace))
                    throw InvalidRecord(record, "expected seven non-empty fields");

                var entry = new BalanceEntry(fields[0], fields[1], fields[2], fields[3],
                    fields[4], fields[5], fields[6]);
                profile ??= entry.Profile;
                if (entry.Profile != profile)
                    throw InvalidRecord(record, "mixed profiles");
                if (entry.Status != "draft" && entry.Status != "rule")
                    throw InvalidRecord(record, "expected status draft or rule");
                if (!entries.TryAdd(entry.Key, entry))
                    throw InvalidRecord(record, $"duplicate key '{entry.Key}'");
            }

            if (entries.Count == 0)
                throw new FormatException("Expected at least one balance entry.");

            return new BalanceCatalog(profile, entries);
        }

        static List<string> ReadRecord(string csv, ref int offset, int record)
        {
            var fields = new List<string>(7);
            while (true)
            {
                fields.Add(ReadField(csv, ref offset, record));
                if (offset == csv.Length) return fields;

                char delimiter = csv[offset++];
                if (delimiter == ',') continue;
                if (delimiter == '\r' && offset < csv.Length && csv[offset] == '\n')
                    offset++;

                if (delimiter == '\r' || delimiter == '\n') return fields;
                throw InvalidRecord(record, "expected a delimiter after the closing quote");
            }
        }

        static string ReadField(string csv, ref int offset, int record)
        {
            if (offset < csv.Length && csv[offset] == '"')
                return ReadQuotedField(csv, ref offset, record);

            int start = offset;
            while (offset < csv.Length)
            {
                char c = csv[offset];
                if (c == ',' || c == '\r' || c == '\n') break;
                if (c == '"') throw InvalidRecord(record, "unexpected quote in an unquoted field");
                offset++;
            }

            return csv.Substring(start, offset - start);
        }

        static string ReadQuotedField(string csv, ref int offset, int record)
        {
            offset++;
            var value = new StringBuilder();
            while (offset < csv.Length)
            {
                char c = csv[offset++];
                if (c == '"')
                {
                    if (offset == csv.Length || csv[offset] != '"')
                        return value.ToString();
                    offset++;
                }

                value.Append(c);
            }

            throw InvalidRecord(record, "unterminated quoted field");
        }

        static FormatException InvalidRecord(int record, string problem) =>
            new FormatException($"Balance CSV record {record}: {problem}.");
    }

    public sealed class BalanceEntry
    {
        public string Profile { get; }
        public string Key { get; }
        public string Value { get; }
        public string Unit { get; }
        public string Constraint { get; }
        public string Source { get; }
        public string Status { get; }

        internal BalanceEntry(string profile, string key, string value, string unit, string constraint,
            string source, string status)
        {
            Profile = profile;
            Key = key;
            Value = value;
            Unit = unit;
            Constraint = constraint;
            Source = source;
            Status = status;
        }

        // Bounds come from the caller. The CSV constraint and approval status are metadata.
        public int ReadInt32(string expectedUnit, int min = int.MinValue, int max = int.MaxValue)
        {
            RequireUnit(expectedUnit);
            if (!int.TryParse(Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ||
                value < min || value > max)
                throw InvalidValue("expected an integer within the requested bounds");

            return value;
        }

        public decimal ReadDecimal(string expectedUnit, decimal min = decimal.MinValue, decimal max = decimal.MaxValue)
        {
            RequireUnit(expectedUnit);
            const NumberStyles syntax = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            if (!decimal.TryParse(Value, syntax, CultureInfo.InvariantCulture, out decimal value) ||
                value < min || value > max)
                throw InvalidValue("expected a decimal within the requested bounds");

            return value;
        }

        public IReadOnlyList<string> ReadSequence()
        {
            RequireUnit("item_sequence");
            var items = Value.Split('|');
            if (Array.Exists(items, item => !IsToken(item)))
                throw InvalidValue("expected non-empty item tokens separated by '|'");

            return Array.AsReadOnly(items);
        }

        public IReadOnlyList<(string Input, string Output)> ReadMappings()
        {
            var parts = Value.Split('|');
            if (Unit == "item_mapping")
            {
                if (parts.Length != 1) throw InvalidValue("expected a single mapping");
            }
            else
            {
                RequireUnit("item_mapping_list");
            }

            var mappings = new (string Input, string Output)[parts.Length];
            var inputs = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < parts.Length; i++)
            {
                var pair = parts[i].Split('>');
                if (pair.Length != 2 || !IsToken(pair[0]) || !IsToken(pair[1]) || !inputs.Add(pair[0]))
                    throw InvalidValue("expected 'input>output' mappings with unique inputs");

                mappings[i] = (pair[0], pair[1]);
            }

            return Array.AsReadOnly(mappings);
        }

        void RequireUnit(string expected)
        {
            if (Unit != expected)
                throw InvalidValue($"expected unit '{expected}', found '{Unit}'");
        }

        static bool IsToken(string value)
        {
            if (value.Length == 0) return false;
            foreach (char c in value)
                if (char.IsWhiteSpace(c) || c == '>' || c == '|') return false;
            return true;
        }

        FormatException InvalidValue(string problem) =>
            new FormatException($"Balance key '{Key}': {problem}.");
    }
}
