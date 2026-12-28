using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ESportsClub.Club
{
    // A data-only reader for the records emitted by the original Mono save system.
    // Class and library names are metadata. They never resolve to code or CLR types.
    internal sealed class LegacyOriginalRecords
    {
        private sealed class Schema
        {
            internal string Name;
            internal string[] Fields;
            internal byte[] Primitives;
        }

        private readonly struct Reference
        {
            internal readonly int Id;
            internal Reference(int id) => Id = id;
        }

        internal sealed class Row
        {
            internal readonly string Type;
            private readonly string[] keys;
            private readonly object[] data;
            private readonly LegacyOriginalRecords source;

            internal Row(LegacyOriginalRecords source, string type, string[] fields, object[] data) =>
                (this.source, Type, keys, this.data) = (source, type, fields, data);

            internal bool Has(string field) => Array.IndexOf(keys, field) >= 0;

            internal object Value(string field)
            {
                int index = Array.IndexOf(keys, field);
                if (index < 0)
                    throw Invalid();
                return source.Resolve(data[index]);
            }

            internal Row Child(string field, string type)
            {
                var row = Value(field) as Row;
                return row?.Type == type ? row : throw Invalid();
            }

            internal string Text(string field, int limit = 256)
            {
                if (Value(field) is not string text || text.Length > limit || text.Any(char.IsControl))
                    throw Invalid();
                return text;
            }

            internal int Integer(string field) => Number(Value(field));

            internal float Real(string field) =>
                Value(field) is float value && float.IsFinite(value) ? value : throw Invalid();

            internal object[] ArrayOf(string field, int limit)
            {
                if (Value(field) is not object[] values || values.Length > limit)
                    throw Invalid();
                return values.Select(source.Resolve).ToArray();
            }

            internal object[] List(string field, int limit)
            {
                if (Value(field) == null)
                    return Array.Empty<object>();
                var list = Value(field) as Row;
                if (list == null || !list.Type.StartsWith("System.Collections.Generic.List`1[", StringComparison.Ordinal))
                    throw Invalid();
                int count = list.Integer("_size");
                if (count < 0 || count > limit || list.Value("_items") is not object[] items || items.Length < count)
                    throw Invalid();
                return items.Take(count).Select(source.Resolve).ToArray();
            }

            internal IEnumerable<Row> Pairs(string field, int limit)
            {
                if (Value(field) == null)
                    yield break;
                var table = Value(field) as Row;
                if (table == null || !table.Type.StartsWith("System.Collections.Generic.Dictionary`2[", StringComparison.Ordinal))
                    throw Invalid();
                if (!table.Has("KeyValuePairs") || table.Value("KeyValuePairs") == null)
                    yield break;
                var seen = new HashSet<object>();
                foreach (var entry in table.ArrayOf("KeyValuePairs", limit))
                {
                    if (entry is not Row row || !row.Type.StartsWith("System.Collections.Generic.KeyValuePair`2[",
                        StringComparison.Ordinal) || !row.Has("value"))
                        throw Invalid();
                    var key = row.Value("key");
                    if (key == null || !seen.Add(key is Row ? Number(key) : key))
                        throw Invalid();
                    yield return row;
                }
            }
        }

        private readonly Dictionary<int, object> objects = new();
        private readonly Dictionary<int, Schema> schemas = new();
        private readonly HashSet<int> references = new();
        private readonly BinaryReader reader;
        private readonly int objectLimit;
        private int budget;
        private static readonly UTF8Encoding Utf8 = new(false, true);

        private static InvalidDataException Invalid() => new("Unsupported or damaged original save data.");

        internal static int Number(object value) => value switch
        {
            int number => number,
            uint number when number <= int.MaxValue => (int)number,
            short number => number,
            byte number => number,
            Row row when row.Value("value__") is int number => number,
            Row row when row.Value("value__") is uint number && number <= int.MaxValue => (int)number,
            _ => throw Invalid()
        };

        internal static Row Read(string path, bool story, out string fingerprint)
        {
            int limit = story ? 4 * 1024 * 1024 : 96 * 1024 * 1024;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                !path.EndsWith(story ? ".savCareer" : ".sav", StringComparison.OrdinalIgnoreCase))
                throw Invalid();
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var input = new BinaryReader(file, Utf8, true);
            if (input.ReadInt32() != 1932684653 || input.ReadInt32() != 5)
                throw Invalid();
            int summary = input.ReadInt32(), body = input.ReadInt32();
            if (summary <= 0 || summary > 1024 * 1024 || body < 18 || body > limit ||
                file.Length != 16L + summary + body)
                throw Invalid();
            file.Position = 0;
            using (var digest = SHA256.Create())
                fingerprint = BitConverter.ToString(digest.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            file.Position = 16L + summary;
            using var encoded = LegacyOriginalSavePreview.OpenBlock(file);
            using var stream = new MemoryStream();
            byte[] buffer = new byte[32768];
            int count;
            while ((count = encoded.Read(buffer, 0, buffer.Length)) != 0)
            {
                if (count > limit - stream.Length)
                    throw Invalid();
                stream.Write(buffer, 0, count);
            }
            stream.Position = 0;
            using var reader = new BinaryReader(stream, Utf8);
            return new LegacyOriginalRecords(reader, story).Root(story ? "EMCareerGame" : "EMGame");
        }

        private LegacyOriginalRecords(BinaryReader input, bool story)
        {
            reader = input;
            objectLimit = story ? 32768 : 1250000;
            budget = story ? 262144 : 10000000;
        }

        private object Resolve(object value) => value is Reference reference ? objects[reference.Id] : value;

        private Row Root(string expected)
        {
            if (reader.ReadByte() != 0 || reader.ReadInt32() != 1 || reader.ReadInt32() != -1 ||
                reader.ReadInt32() != 1 || reader.ReadInt32() != 0)
                throw Invalid();
            while (true)
            {
                byte tag = reader.ReadByte();
                if (tag == 11)
                    break;
                if (tag == 12)
                    Library();
                else if (tag is 1 or 4 or 5 or 6 or 7 or 15 or 16 or 17)
                    Record(tag, 0);
                else
                    throw Invalid();
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length || references.Any(id => !objects.ContainsKey(id)) ||
                !objects.TryGetValue(1, out var value) || value is not Row root || root.Type != expected)
                throw Invalid();
            return root;
        }

        private void Library()
        {
            if (reader.ReadInt32() <= 0)
                throw Invalid();
            StringValue();
        }

        private string StringValue()
        {
            int size = 0;
            for (int shift = 0; shift <= 21; shift += 7)
            {
                int b = reader.ReadByte();
                size |= (b & 127) << shift;
                if (b >= 128)
                    continue;
                if (size > 1024 * 1024 || size > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw Invalid();
                return Utf8.GetString(reader.ReadBytes(size));
            }
            throw Invalid();
        }

        private byte Next()
        {
            byte tag;
            while ((tag = reader.ReadByte()) == 12)
                Library();
            return tag;
        }

        private object Record(byte tag, int depth)
        {
            if (depth > 64)
                throw Invalid();
            if (tag == 10)
                return null;
            if (tag == 8)
                return Primitive(reader.ReadByte());
            int id = reader.ReadInt32();
            if (id == 0)
                throw Invalid();
            if (tag == 9)
            {
                references.Add(id);
                if (references.Count > objectLimit)
                    throw Invalid();
                return new Reference(id);
            }
            if (objects.Count >= objectLimit || !objects.TryAdd(id, null))
                throw Invalid();
            object value;
            if (tag == 6)
                value = StringValue();
            else if (tag is 7 or 15 or 16 or 17)
                value = ReadArray(tag, depth);
            else
            {
                Schema layout;
                if (tag == 1)
                {
                    if (!schemas.TryGetValue(reader.ReadInt32(), out layout))
                        throw Invalid();
                }
                else if (tag == 4 || tag == 5)
                {
                    layout = Layout(tag == 5);
                    schemas.Add(id, layout);
                }
                else
                    throw Invalid();
                int count = layout.Fields.Length;
                Reserve(count);
                var values = new object[count];
                for (int i = 0; i < count; i++)
                    values[i] = layout.Primitives[i] == 0 ? Record(Next(), depth + 1) : Primitive(layout.Primitives[i]);
                value = new Row(this, layout.Name, layout.Fields, values);
            }
            objects[id] = value;
            return value;
        }

        private void Reserve(int count)
        {
            if (count < 0 || count > budget)
                throw Invalid();
            budget -= count;
        }

        private Schema Layout(bool library)
        {
            string name = StringValue();
            int count = reader.ReadInt32();
            if (count < 0 || count > 2048 || schemas.Count > 8192)
                throw Invalid();
            var fields = new string[count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
                if (!seen.Add(fields[i] = StringValue()))
                    throw Invalid();
            var types = reader.ReadBytes(count);
            if (types.Length != count)
                throw Invalid();
            for (int i = 0; i < count; i++)
                types[i] = TypeInfo(types[i]);
            if (library && reader.ReadInt32() <= 0)
                throw Invalid();
            return new Schema { Name = name, Fields = fields, Primitives = types };
        }

        private byte TypeInfo(byte code)
        {
            if (code == 0)
                return reader.ReadByte();
            if (code == 3 || code == 4)
            {
                StringValue();
                if (code == 4 && reader.ReadInt32() <= 0)
                    throw Invalid();
            }
            else if (code == 7)
                reader.ReadByte();
            else if (code is not (1 or 2 or 5 or 6))
                throw Invalid();
            return 0;
        }

        private object[] ReadArray(byte tag, int depth)
        {
            byte primitive = 0;
            int length;
            if (tag == 7)
            {
                byte shape = reader.ReadByte();
                int rank = reader.ReadInt32();
                if (shape > 2 || rank < 1 || rank > 8)
                    throw Invalid();
                length = 1;
                for (int i = 0; i < rank; i++)
                {
                    int n = reader.ReadInt32();
                    if (n < 0 || n > budget / Math.Max(1, length))
                        throw Invalid();
                    length *= n;
                }
                primitive = TypeInfo(reader.ReadByte());
            }
            else
            {
                length = reader.ReadInt32();
                if (tag == 15)
                    primitive = reader.ReadByte();
            }
            Reserve(length);
            var result = new object[length];
            for (int pos = 0; pos < length; pos++)
            {
                if (primitive != 0)
                    result[pos] = Primitive(primitive);
                else
                {
                    byte code = Next();
                    if (code == 13 || code == 14)
                    {
                        int run = code == 13 ? reader.ReadByte() : reader.ReadInt32();
                        if (run <= 0 || run > length - pos)
                            throw Invalid();
                        pos += run - 1;
                    }
                    else
                        result[pos] = Record(code, depth + 1);
                }
            }
            return result;
        }

        private object Primitive(byte type) => type switch
        {
            1 => reader.ReadByte() switch { 0 => false, 1 => true, _ => throw Invalid() },
            2 => reader.ReadByte(),
            3 => reader.ReadChar(),
            5 => StringValue(),
            6 => reader.ReadDouble(),
            7 => reader.ReadInt16(),
            8 => reader.ReadInt32(),
            9 or 12 or 13 => reader.ReadInt64(),
            10 => reader.ReadSByte(),
            11 => reader.ReadSingle(),
            14 => reader.ReadUInt16(),
            15 => reader.ReadUInt32(),
            16 => reader.ReadUInt64(),
            _ => throw Invalid()
        };
    }
}
