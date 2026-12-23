using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace BoxAverageTracker
{
    // Saves and restores what the tracker knows about a game (the drop
    // tracker and the box cycle) as text, for Save game / Load game.
    //
    // Every field of the tracker's own objects is written by name, as its
    // declared type. Reading only ever creates the types the fields are
    // declared as (the tracker's own classes, numbers, text, times and lists
    // of them): nothing in the file can name a type, so a save file can't
    // make the program create anything else. Fields it doesn't know (an older
    // or newer version) are skipped and keep their value.
    public static class TrackerState
    {
        // Fields that are only working space or point at another object.
        private static readonly HashSet<string> Skipped = new HashSet<string>
        {
            "m_LastBox", "m_SplitDrops", "m_SplitIdx", "m_SplitAllowed", "m_SplitFirstAllowed",
        };

        private static readonly Assembly Own = typeof(TrackerState).Assembly;

        public static string Save(object obj)
        {
            var sb = new StringBuilder();
            Write(sb, obj, obj.GetType());
            return sb.ToString();
        }

        // Puts the saved values into obj (an existing object of the same type).
        public static void LoadInto(object obj, string text)
        {
            int pos = 0;
            object parsed = Parse(text, ref pos);
            if (parsed is Dictionary<string, object> fields) Fill(obj, obj.GetType(), fields);
        }

        // ------------------------------------------------------------------
        // Which fields: every instance field of the tracker's own types (and
        // their base types), except delegates, plain objects (locks) and the
        // skipped ones.

        private static IEnumerable<FieldInfo> Fields(Type t)
        {
            for (var type = t; type != null && type.Assembly == Own; type = type.BaseType)
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsNotSerialized || Skipped.Contains(f.Name) || f.FieldType == typeof(object)) continue;
                    if (typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                    if (!Supported(f.FieldType)) continue;
                    yield return f;
                }
        }

        private static bool Supported(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(DateTime) || t == typeof(TimeSpan) || t == typeof(decimal)) return true;
            var under = Nullable.GetUnderlyingType(t);
            if (under != null) return Supported(under);
            if (t.IsArray) return t.GetArrayRank() == 1 && Supported(t.GetElementType());
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Stack<>) || def == typeof(Queue<>))
                    return Supported(args[0]);
                if (def == typeof(Dictionary<,>) || def == typeof(KeyValuePair<,>))
                    return Supported(args[0]) && Supported(args[1]);
                return false;
            }
            // The tracker's own classes and structs (not UI types).
            return IsOwnObject(t);
        }

        private static bool IsOwnObject(Type t)
        {
            if (t.Assembly != Own || t.IsEnum) return false;
            for (var b = t; b != null; b = b.BaseType)
                if (b.Namespace != null && b.Namespace.StartsWith("System.Windows")) return false;
            return true;
        }

        // ------------------------------------------------------------------
        // Writing (a small JSON).

        private static void Write(StringBuilder sb, object v, Type t)
        {
            if (v == null) { sb.Append("null"); return; }
            var under = Nullable.GetUnderlyingType(t);
            if (under != null) t = under;
            if (t == typeof(string)) { WriteString(sb, (string)v); return; }
            if (t == typeof(bool)) { sb.Append((bool)v ? "true" : "false"); return; }
            if (t.IsEnum) { sb.Append(System.Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture)); return; }
            if (t == typeof(DateTime)) { sb.Append(((DateTime)v).Ticks.ToString(CultureInfo.InvariantCulture)); return; }
            if (t == typeof(TimeSpan)) { sb.Append(((TimeSpan)v).Ticks.ToString(CultureInfo.InvariantCulture)); return; }
            if (t == typeof(float)) { sb.Append(((float)v).ToString("R", CultureInfo.InvariantCulture)); return; }
            if (t == typeof(double)) { sb.Append(((double)v).ToString("R", CultureInfo.InvariantCulture)); return; }
            if (t.IsPrimitive || t == typeof(decimal)) { sb.Append(System.Convert.ToString(v, CultureInfo.InvariantCulture)); return; }
            if (t.IsArray)
            {
                WriteList(sb, (IEnumerable)v, t.GetElementType());
                return;
            }
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (def == typeof(Stack<>))
                {
                    // A stack lists top first: write bottom first, to push back in order.
                    var items = ((IEnumerable)v).Cast<object>().Reverse().ToList();
                    WriteList(sb, items, args[0]);
                    return;
                }
                if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Queue<>)) { WriteList(sb, (IEnumerable)v, args[0]); return; }
                if (def == typeof(KeyValuePair<,>))
                {
                    sb.Append('[');
                    Write(sb, t.GetProperty("Key").GetValue(v), args[0]);
                    sb.Append(',');
                    Write(sb, t.GetProperty("Value").GetValue(v), args[1]);
                    sb.Append(']');
                    return;
                }
                if (def == typeof(Dictionary<,>))
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (DictionaryEntry e in (IDictionary)v)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append('[');
                        Write(sb, e.Key, args[0]);
                        sb.Append(',');
                        Write(sb, e.Value, args[1]);
                        sb.Append(']');
                    }
                    sb.Append(']');
                    return;
                }
            }
            sb.Append('{');
            bool firstField = true;
            foreach (var f in Fields(t))
            {
                if (!firstField) sb.Append(',');
                firstField = false;
                WriteString(sb, f.Name);
                sb.Append(':');
                Write(sb, f.GetValue(v), f.FieldType);
            }
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, IEnumerable items, Type element)
        {
            sb.Append('[');
            bool first = true;
            foreach (var x in items)
            {
                if (!first) sb.Append(',');
                first = false;
                Write(sb, x, element);
            }
            sb.Append(']');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        // ------------------------------------------------------------------
        // Reading: text into plain values (dictionary, list, string, number,
        // bool, null), then into the declared types.

        private static object Parse(string s, ref int p)
        {
            SkipSpace(s, ref p);
            if (p >= s.Length) throw new FormatException("end of text");
            char c = s[p];
            if (c == '{')
            {
                p++;
                var d = new Dictionary<string, object>();
                SkipSpace(s, ref p);
                if (s[p] == '}') { p++; return d; }
                while (true)
                {
                    SkipSpace(s, ref p);
                    string key = (string)Parse(s, ref p);
                    SkipSpace(s, ref p);
                    Expect(s, ref p, ':');
                    d[key] = Parse(s, ref p);
                    SkipSpace(s, ref p);
                    if (s[p] == ',') { p++; continue; }
                    Expect(s, ref p, '}');
                    return d;
                }
            }
            if (c == '[')
            {
                p++;
                var l = new List<object>();
                SkipSpace(s, ref p);
                if (s[p] == ']') { p++; return l; }
                while (true)
                {
                    l.Add(Parse(s, ref p));
                    SkipSpace(s, ref p);
                    if (s[p] == ',') { p++; continue; }
                    Expect(s, ref p, ']');
                    return l;
                }
            }
            if (c == '"')
            {
                p++;
                var sb = new StringBuilder();
                while (s[p] != '"')
                {
                    if (s[p] == '\\')
                    {
                        p++;
                        if (s[p] == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(p + 1, 4), 16)); p += 5; }
                        else sb.Append(s[p++]);
                    }
                    else sb.Append(s[p++]);
                }
                p++;
                return sb.ToString();
            }
            int start = p;
            while (p < s.Length && ",]}: \r\n\t".IndexOf(s[p]) < 0) p++;
            string word = s.Substring(start, p - start);
            if (word == "null") return null;
            if (word == "true") return true;
            if (word == "false") return false;
            return word; // a number, converted once its type is known
        }

        private static void SkipSpace(string s, ref int p) { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }

        private static void Expect(string s, ref int p, char c)
        {
            if (p >= s.Length || s[p] != c) throw new FormatException("expected " + c);
            p++;
        }

        private static void Fill(object obj, Type t, Dictionary<string, object> values)
        {
            foreach (var f in Fields(t))
            {
                if (!values.TryGetValue(f.Name, out object raw)) continue;
                try
                {
                    var current = f.GetValue(obj);
                    // One of the tracker's own objects already there: fill it in
                    // place (anything holding it keeps the same object).
                    if (current != null && raw is Dictionary<string, object> inner && IsOwnObject(f.FieldType))
                        Fill(current, f.FieldType, inner);
                    else
                        f.SetValue(obj, ToValue(raw, f.FieldType));
                }
                catch (Exception) { /* a value that doesn't fit: keep it as it is */ }
            }
        }

        private static object ToValue(object raw, Type t)
        {
            if (raw == null) return t.IsValueType && Nullable.GetUnderlyingType(t) == null ? Activator.CreateInstance(t) : null;
            var under = Nullable.GetUnderlyingType(t);
            if (under != null) t = under;
            if (t == typeof(string)) return (string)raw;
            if (t == typeof(bool)) return (bool)raw;
            if (t.IsEnum) return Enum.ToObject(t, long.Parse((string)raw, CultureInfo.InvariantCulture));
            if (t == typeof(DateTime)) return new DateTime(long.Parse((string)raw, CultureInfo.InvariantCulture));
            if (t == typeof(TimeSpan)) return new TimeSpan(long.Parse((string)raw, CultureInfo.InvariantCulture));
            if (t.IsPrimitive || t == typeof(decimal)) return System.Convert.ChangeType((string)raw, t, CultureInfo.InvariantCulture);
            if (t.IsArray)
            {
                var items = (List<object>)raw;
                var arr = Array.CreateInstance(t.GetElementType(), items.Count);
                for (int i = 0; i < items.Count; i++) arr.SetValue(ToValue(items[i], t.GetElementType()), i);
                return arr;
            }
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Stack<>) || def == typeof(Queue<>))
                {
                    var coll = Activator.CreateInstance(t);
                    var add = t.GetMethod(def == typeof(Stack<>) ? "Push" : def == typeof(Queue<>) ? "Enqueue" : "Add");
                    foreach (var x in (List<object>)raw) add.Invoke(coll, new[] { ToValue(x, args[0]) });
                    return coll;
                }
                if (def == typeof(KeyValuePair<,>))
                {
                    var pair = (List<object>)raw;
                    return Activator.CreateInstance(t, ToValue(pair[0], args[0]), ToValue(pair[1], args[1]));
                }
                if (def == typeof(Dictionary<,>))
                {
                    var dict = (IDictionary)Activator.CreateInstance(t);
                    foreach (var x in (List<object>)raw)
                    {
                        var pair = (List<object>)x;
                        dict[ToValue(pair[0], args[0])] = ToValue(pair[1], args[1]);
                    }
                    return dict;
                }
            }
            if (!Supported(t)) throw new InvalidCastException(t.Name);
            // One of the tracker's own types: made as usual, then filled in.
            object o = Activator.CreateInstance(t, nonPublic: true);
            Fill(o, t, (Dictionary<string, object>)raw);
            return o;
        }
    }
}
