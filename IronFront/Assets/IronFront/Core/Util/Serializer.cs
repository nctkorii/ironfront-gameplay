using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace IronFront.Core.Util
{
    /// <summary>
    /// Reflection-based JSON (de)serialiser for the game state: public instance fields of classes and structs,
    /// lists, arrays, dictionaries keyed by string/int/enum, enums (by name) and value tuples.
    /// Fields marked [NonSerialized] are skipped.
    /// </summary>
    public static class Serializer
    {
        public static string ToJson(object o) => Json.Write(ToTree(o));

        public static T FromJson<T>(string json) => (T)FromTree(Json.Parse(json), typeof(T));

        static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

        static FieldInfo[] Fields(Type t)
        {
            lock (FieldCache)
            {
                if (FieldCache.TryGetValue(t, out var f)) return f;
                var list = new List<FieldInfo>();
                foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!fi.IsNotSerialized && !fi.IsLiteral) list.Add(fi);
                return FieldCache[t] = list.ToArray();
            }
        }

        static object ToTree(object v)
        {
            switch (v)
            {
                case null: return null;
                case string s: return s;
                case bool b: return b;
                case double d: return double.IsNaN(d) || double.IsInfinity(d) ? null : (object)d;
                case float f: return float.IsNaN(f) || float.IsInfinity(f) ? null : (object)(double)f;
                case int i: return i;
                case long l: return l;
                case byte by: return (int)by;
                case char c: return c.ToString();
                case Enum e: return e.ToString();
                case IDictionary dict:
                {
                    var o = new Dictionary<string, object>();
                    foreach (DictionaryEntry kv in dict) o[Convert.ToString(kv.Key, CultureInfo.InvariantCulture)] = ToTree(kv.Value);
                    return o;
                }
                case IEnumerable e:
                {
                    var l = new List<object>();
                    foreach (var x in e) l.Add(ToTree(x));
                    return l;
                }
            }
            var obj = new Dictionary<string, object>();
            foreach (var f in Fields(v.GetType())) obj[f.Name] = ToTree(f.GetValue(v));
            return obj;
        }

        static object FromTree(object node, Type t)
        {
            if (node == null)
            {
                if (t == typeof(double)) return double.NaN;
                if (t == typeof(float)) return float.NaN;
                return t.IsValueType ? Activator.CreateInstance(t) : null;
            }
            if (t == typeof(string)) return node as string ?? Convert.ToString(node, CultureInfo.InvariantCulture);
            if (t == typeof(double)) return Json.Num(node);
            if (t == typeof(float)) return (float)Json.Num(node);
            if (t == typeof(int)) return (int)Math.Round(Json.Num(node));
            if (t == typeof(long)) return (long)Math.Round(Json.Num(node));
            if (t == typeof(byte)) return (byte)Math.Round(Json.Num(node));
            if (t == typeof(bool)) return node is bool b ? b : Json.Num(node) != 0;
            if (t == typeof(char)) { var s = node as string; return string.IsNullOrEmpty(s) ? '\0' : s[0]; }
            if (t.IsEnum) return node is string es ? Enum.Parse(t, es) : Enum.ToObject(t, (int)Json.Num(node));

            if (t.IsArray)
            {
                var src = Json.Arr(node);
                var et = t.GetElementType();
                var arr = Array.CreateInstance(et, src.Count);
                for (int i = 0; i < src.Count; i++) arr.SetValue(FromTree(src[i], et), i);
                return arr;
            }
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (def == typeof(List<>))
                {
                    var list = (IList)Activator.CreateInstance(t);
                    foreach (var x in Json.Arr(node)) list.Add(FromTree(x, args[0]));
                    return list;
                }
                if (def == typeof(Dictionary<,>))
                {
                    var dict = (IDictionary)Activator.CreateInstance(t);
                    foreach (var kv in Json.Obj(node)) dict[ParseKey(kv.Key, args[0])] = FromTree(kv.Value, args[1]);
                    return dict;
                }
                if (def == typeof(HashSet<>))
                {
                    var set = Activator.CreateInstance(t);
                    var add = t.GetMethod("Add");
                    foreach (var x in Json.Arr(node)) add.Invoke(set, new[] { FromTree(x, args[0]) });
                    return set;
                }
            }
            var obj = Activator.CreateInstance(t);
            var map = Json.Obj(node);
            foreach (var f in Fields(t))
                if (map.TryGetValue(f.Name, out var child)) f.SetValue(obj, FromTree(child, f.FieldType));
            return obj;
        }

        static object ParseKey(string k, Type t)
        {
            if (t == typeof(string)) return k;
            if (t == typeof(int)) return int.Parse(k, CultureInfo.InvariantCulture);
            if (t == typeof(long)) return long.Parse(k, CultureInfo.InvariantCulture);
            if (t.IsEnum) return Enum.Parse(t, k);
            return Convert.ChangeType(k, t, CultureInfo.InvariantCulture);
        }
    }
}
