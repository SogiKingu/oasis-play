// Streams LaunchBox Metadata.xml and keeps only the platforms we use.
using System;
using System.Collections.Generic;
using System.Xml;

namespace GameLauncher
{
    public class LbGame
    {
        public string Id, Name, Platform, Overview, ReleaseDate, ReleaseYear, Developer, Publisher, Genres, MaxPlayers, Rating, Coop;   // Coop: "true" = the players play together (co-op), "false" = against each other
        public List<string> AltNames = new List<string>();
    }

    public static class LaunchBox
    {
        public static List<LbGame> Read(string path, string[] platforms)
        {
            var wanted = new HashSet<string>(platforms, StringComparer.OrdinalIgnoreCase);
            bool takeAll = platforms.Length == 0;
            var games = new List<LbGame>();
            var byId = new Dictionary<string, LbGame>();
            var alt = new List<KeyValuePair<string, string>>();
            var settings = new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore };
            using (var r = XmlReader.Create(path, settings))
            {
                while (r.Read())
                {
                    if (r.NodeType != XmlNodeType.Element) continue;
                    if (r.Name == "Game" && r.Depth == 1)
                    {
                        var g = new LbGame();
                        var sub = r.ReadSubtree(); sub.Read();
                        sub.Read();
                        while (!sub.EOF)
                        {
                            if (sub.NodeType != XmlNodeType.Element || sub.Depth != 1) { sub.Read(); continue; }
                            string n = sub.Name; string v = sub.ReadElementContentAsString();
                            switch (n)
                            {
                                case "Name": g.Name = v; break;
                                case "Platform": g.Platform = v; break;
                                case "Overview": g.Overview = v; break;
                                case "ReleaseDate": g.ReleaseDate = v; break;
                                case "ReleaseYear": g.ReleaseYear = v; break;
                                case "Developer": g.Developer = v; break;
                                case "Publisher": g.Publisher = v; break;
                                case "Genres": g.Genres = v; break;
                                case "MaxPlayers": g.MaxPlayers = v; break;
                                case "CommunityRating": g.Rating = v; break;
                                case "DatabaseID": g.Id = v; break;
                                case "Cooperative": g.Coop = v; break;
                            }
                        }
                        if (g.Platform != null && (takeAll || wanted.Contains(g.Platform))) { games.Add(g); if (g.Id != null) byId[g.Id] = g; }
                    }
                    else if (r.Name == "GameAlternateName" && r.Depth == 1)
                    {
                        string id = null, name = null;
                        var sub = r.ReadSubtree(); sub.Read();
                        sub.Read();
                        while (!sub.EOF)
                        {
                            if (sub.NodeType != XmlNodeType.Element || sub.Depth != 1) { sub.Read(); continue; }
                            string n = sub.Name; string v = sub.ReadElementContentAsString();
                            if (n == "DatabaseID") id = v; else if (n == "AlternateName") name = v;
                        }
                        if (id != null && name != null) alt.Add(new KeyValuePair<string, string>(id, name));
                    }
                }
            }
            foreach (var a in alt) { LbGame g; if (byId.TryGetValue(a.Key, out g)) g.AltNames.Add(a.Value); }
            return games;
        }
    }
}
