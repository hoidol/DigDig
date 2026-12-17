using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// (2026-12-17) 서버 게임 수치(RemoteGameData)용 JSON. 읽기 = Firebase에 들어 있는 MiniJSON, 쓰기 = 여기(float를 짧게·보기 좋게)
// 값 = Dictionary<string, object> · IList · string · bool · 숫자 · null
public static class GameDataJson
{
    public static Dictionary<string, object> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try { return Google.MiniJSON.Json.Deserialize(json) as Dictionary<string, object>; }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning($"[GameDataJson] 읽기 실패 : {e.Message}");
            return null;
        }
    }

    public static string Serialize(object value, bool pretty = false)
    {
        var sb = new StringBuilder();
        Write(sb, value, pretty, 0);
        return sb.ToString();
    }

    static void Write(StringBuilder sb, object v, bool pretty, int depth)
    {
        switch (v)
        {
            case null: sb.Append("null"); return;
            case string s: WriteString(sb, s); return;
            case bool b: sb.Append(b ? "true" : "false"); return;
            case float f: sb.Append(FormatFloat(f)); return;
            case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
            case int or long or short or byte or uint or ulong: sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return;
            case Enum e: WriteString(sb, e.ToString()); return;
            case IDictionary dict:
            {
                var keys = dict.Keys.Cast<object>().Select(k => k.ToString()).ToList();
                sb.Append('{');
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    NewLine(sb, pretty, depth + 1);
                    WriteString(sb, keys[i]);
                    sb.Append(pretty ? ": " : ":");
                    Write(sb, dict[keys[i]], pretty, depth + 1);
                }
                if (keys.Count > 0) NewLine(sb, pretty, depth);
                sb.Append('}');
                return;
            }
            case IList list:
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(pretty ? ", " : ",");
                    Write(sb, list[i], pretty, depth + 1);
                }
                sb.Append(']');
                return;
            }
            default: WriteString(sb, Convert.ToString(v, CultureInfo.InvariantCulture)); return;
        }
    }

    public static string FormatFloat(float f) => f.ToString("R", CultureInfo.InvariantCulture);

    static void NewLine(StringBuilder sb, bool pretty, int depth)
    {
        if (!pretty) return;
        sb.Append('\n');
        sb.Append(' ', depth * 2);
    }

    static void WriteString(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
