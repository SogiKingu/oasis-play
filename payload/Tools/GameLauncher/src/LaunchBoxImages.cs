// Streams LaunchBox Metadata.xml: finds DatabaseIDs for "Name|Platform" keys, then collects their GameImage records.
using System;
using System.Collections.Generic;
using System.Xml;

namespace GameLauncher
{
    public class LbImage { public string Id, FileName, Type, Region; }

    public static class LaunchBoxImages
    {
        // keys: "name|platform" (case-insensitive). Returns key -> images.
        public static Dictionary<string, List<LbImage>> Read(string path, string[] keys)
        {
            var want = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            var idToKey = new Dictionary<string, string>();
            var result = new Dictionary<string, List<LbImage>>(StringComparer.OrdinalIgnoreCase);
            var settings = new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore };
            using (var r = XmlReader.Create(path, settings))
            {
                while (r.Read())
                {
                    if (r.NodeType != XmlNodeType.Element || r.Depth != 1) continue;
                    bool isGame = r.Name == "Game", isImg = r.Name == "GameImage";
                    if (!isGame && !isImg) continue;
                    var f = new Dictionary<string, string>();
                    var sub = r.ReadSubtree(); sub.Read(); sub.Read();
                    while (!sub.EOF)
                    {
                        if (sub.NodeType != XmlNodeType.Element || sub.Depth != 1) { sub.Read(); continue; }
                        string n = sub.Name; f[n] = sub.ReadElementContentAsString();
                    }
                    string id; f.TryGetValue("DatabaseID", out id);
                    if (id == null) continue;
                    if (isGame)
                    {
                        string name, pl; f.TryGetValue("Name", out name); f.TryGetValue("Platform", out pl);
                        string k = name + "|" + pl;
                        if (want.Contains(k) && !idToKey.ContainsKey(id)) { idToKey[id] = k; result[k] = new List<LbImage>(); }
                    }
                    else
                    {
                        string k; if (!idToKey.TryGetValue(id, out k)) continue;
                        string fn, ty, rg; f.TryGetValue("FileName", out fn); f.TryGetValue("Type", out ty); f.TryGetValue("Region", out rg);
                        result[k].Add(new LbImage { Id = id, FileName = fn, Type = ty, Region = rg });
                    }
                }
            }
            return result;
        }
    }
}
