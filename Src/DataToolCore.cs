using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
using System.Xml;
using System.IO;

namespace ShutdownTool
{
    /// <summary>v19.37 离线数据格式工具箱：JSON / XML / CSV 互转与格式化，不联网、不依赖 Python。</summary>
    static class DataToolCore
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static string PrettyJson(string text, out string error)
        {
            error = "";
            if (!ValidateJson(text, out error)) return "";
            StringBuilder sb = new StringBuilder(text.Length + 64);
            int indent = 0;
            bool inStr = false, esc = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inStr)
                {
                    sb.Append(c);
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                    continue;
                }
                if (c == '"')
                {
                    inStr = true;
                    sb.Append(c);
                }
                else if (c == '{' || c == '[')
                {
                    sb.Append(c);
                    indent++;
                    sb.Append("\r\n");
                    sb.Append(' ', indent * 2);
                }
                else if (c == '}' || c == ']')
                {
                    indent--;
                    if (indent < 0) indent = 0;
                    sb.Append("\r\n");
                    sb.Append(' ', indent * 2);
                    sb.Append(c);
                }
                else if (c == ',')
                {
                    sb.Append(c);
                    sb.Append("\r\n");
                    sb.Append(' ', indent * 2);
                }
                else if (c == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static string MinifyJson(string text, out string error)
        {
            error = "";
            if (!ValidateJson(text, out error)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            bool inStr = false, esc = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inStr)
                {
                    sb.Append(c);
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                }
                else if (c == '"')
                {
                    inStr = true;
                    sb.Append(c);
                }
                else if (!char.IsWhiteSpace(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static bool ValidateJson(string text, out string error)
        {
            error = "";
            if (text == null || text.Trim().Length == 0)
            {
                error = "内容为空";
                return false;
            }
            try
            {
                Json.DeserializeObject(text);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string FormatXml(string text, out string error)
        {
            error = "";
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(text);
                StringBuilder sb = new StringBuilder();
                XmlWriterSettings ws = new XmlWriterSettings();
                ws.Indent = true;
                ws.IndentChars = "  ";
                ws.NewLineChars = "\r\n";
                ws.OmitXmlDeclaration = false;
                ws.Encoding = new UTF8Encoding(false);
                using (XmlWriter w = XmlWriter.Create(sb, ws)) doc.Save(w);
                return sb.ToString();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return "";
            }
        }

        public static string CsvToJson(string text, out string error)
        {
            error = "";
            try
            {
                List<string[]> rows = ParseCsv(text);
                if (rows.Count == 0)
                {
                    error = "CSV 没有数据行";
                    return "";
                }
                string[] head = rows[0];
                if (head.Length == 0)
                {
                    error = "CSV 表头为空";
                    return "";
                }
                Dictionary<string, int> used = new Dictionary<string, int>();
                string[] names = new string[head.Length];
                for (int i = 0; i < head.Length; i++)
                {
                    string n = head[i] == null ? "" : head[i].Trim();
                    if (n.Length == 0) n = "column" + (i + 1);
                    if (used.ContainsKey(n))
                    {
                        used[n]++;
                        n = n + "_" + used[n];
                    }
                    else used[n] = 1;
                    names[i] = n;
                }

                StringBuilder sb = new StringBuilder();
                sb.Append("[");
                for (int r = 1; r < rows.Count; r++)
                {
                    if (r > 1) sb.Append(",");
                    sb.Append("{");
                    for (int c = 0; c < names.Length; c++)
                    {
                        if (c > 0) sb.Append(",");
                        sb.Append(Json.Serialize(names[c]));
                        sb.Append(":");
                        string v = c < rows[r].Length ? rows[r][c] : "";
                        sb.Append(Json.Serialize(v));
                    }
                    sb.Append("}");
                }
                sb.Append("]");
                return sb.ToString();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return "";
            }
        }

        public static string JsonToCsv(string text, out string error)
        {
            error = "";
            try
            {
                object root = Json.DeserializeObject(text);
                List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
                if (root is object[])
                {
                    object[] arr = (object[])root;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                        if (d == null) throw new InvalidOperationException("JSON 数组的第 " + (i + 1) + " 项不是对象");
                        rows.Add(d);
                    }
                }
                else if (root is Dictionary<string, object>)
                {
                    rows.Add((Dictionary<string, object>)root);
                }
                else throw new InvalidOperationException("JSON 根必须是对象或对象数组");

                List<string> keys = new List<string>();
                foreach (Dictionary<string, object> d in rows)
                    foreach (string k in d.Keys)
                        if (!keys.Contains(k)) keys.Add(k);
                if (keys.Count == 0) throw new InvalidOperationException("JSON 对象没有字段");

                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(CsvField(keys[i]));
                }
                sb.Append("\r\n");
                foreach (Dictionary<string, object> d in rows)
                {
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(",");
                        object v = d.ContainsKey(keys[i]) ? d[keys[i]] : null;
                        string s;
                        if (v == null) s = "";
                        else if (v is string) s = (string)v;
                        else if (v is Dictionary<string, object> || v is object[]) s = Json.Serialize(v);
                        else s = v.ToString();
                        sb.Append(CsvField(s));
                    }
                    sb.Append("\r\n");
                }
                return sb.ToString();
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return "";
            }
        }

        public static List<string[]> ParseCsv(string text)
        {
            List<string[]> rows = new List<string[]>();
            if (text == null) return rows;
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else inQuotes = false;
                    }
                    else field.Append(c);
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    row.Add(field.ToString());
                    field.Length = 0;
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString());
                    field.Length = 0;
                    if (row.Count > 0 && !(row.Count == 1 && row[0].Length == 0)) rows.Add(row.ToArray());
                    row.Clear();
                }
                else field.Append(c);
            }
            if (inQuotes) throw new InvalidOperationException("CSV 引号未闭合");
            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                if (row.Count > 0 && !(row.Count == 1 && row[0].Length == 0)) rows.Add(row.ToArray());
            }
            return rows;
        }

        static string CsvField(string s)
        {
            if (s == null) return "";
            bool need = s.IndexOf(',') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0;
            if (!need) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        public static string SelfTest()
        {
            StringBuilder sb = new StringBuilder();
            string err = "";
            string json = "{\"a\":1,\"b\":[true,\"x,y\"],\"c\":{\"d\":null}}";
            string pretty = PrettyJson(json, out err);
            sb.AppendLine("pretty_ok=" + (err.Length == 0 && pretty.Contains("\r\n")) + " err=" + err);
            string mini = MinifyJson(pretty, out err);
            sb.AppendLine("minify_ok=" + (err.Length == 0 && mini == json) + " out=" + mini);
            sb.AppendLine("bad_json_err=" + (!ValidateJson("{\"a\":", out err)) + " msg=" + err);

            string csv = "name,note\r\nAlice,\"a,b\"\r\nBob,\"line1\r\nline2\"";
            string cj = CsvToJson(csv, out err);
            sb.AppendLine("csv2json_ok=" + (err.Length == 0 && cj.Contains("Alice") && cj.Contains("line1")) + " err=" + err);
            string back = JsonToCsv(cj, out err);
            sb.AppendLine("json2csv_ok=" + (err.Length == 0 && back.Contains("\"a,b\"")) + " err=" + err);
            string xml = FormatXml("<root><a>1</a><b><c>x</c></b></root>", out err);
            sb.AppendLine("xml_ok=" + (err.Length == 0 && xml.Contains("<a>1</a>")) + " err=" + err);
            return sb.ToString();
        }
    }
}
