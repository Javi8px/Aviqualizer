using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Aviqualizer
{
    /// <summary>One timed line of a lyric sheet.</summary>
    public sealed class LyricLine
    {
        public TimeSpan Time { get; init; }
        public string Text { get; init; }
    }

    /// <summary>What a lyric lookup produced: timed lines, or a reason there are none.</summary>
    public sealed class LyricSheet
    {
        public List<LyricLine> Lines { get; } = new();

        public bool Instrumental { get; set; }

        public string Credit { get; set; } = string.Empty;
    }

    /// <summary>
    /// Time-synced lyrics from LRCLIB (lrclib.net): a free, open library with LRC line
    /// timings, no key and no account. One request per track, and every answer — hit or
    /// miss — is cached under %AppData%\Aviqualizer\lyrics, so a track that played once
    /// keeps its lyrics offline and a track without lyrics is never asked for twice.
    /// </summary>
    public static class Lyrics
    {
        private sealed class Record
        {
            public string TrackName = string.Empty;
            public string ArtistName = string.Empty;
            public string Synced = string.Empty;
            public double Duration;
            public bool Instrumental;
        }

        private sealed class Cached
        {
            public string Synced { get; set; }
            public bool Instrumental { get; set; }
            public string Credit { get; set; }
        }

        private static readonly HttpClient Http = CreateClient();

        // [mm:ss.xx], [mm:ss:xx] and [hh:mm:ss] all appear in the wild
        private static readonly Regex Stamp = new(
            @"\[(\d{1,2}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);

        private static readonly Regex OffsetTag = new(
            @"\[offset:\s*([+-]?\d+)\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // any bracketed tail: "(Official Video)", "[Remastered 2011]"
        private static readonly Regex Brackets = new(
            @"[\(\[]\s*[^\)\]]*[\)\]]", RegexOptions.Compiled);

        // the bracketed words that only ever describe a video, never a song title
        private static readonly Regex VideoWords = new(
            @"[\(\[]\s*[^\)\]]*\b(official|video|audio|lyric[s]?|visuali[sz]er|remaster(ed)?|hd|hq|4k|8k|mv|m/v|live|performance|version|edit|explicit|clean|color coded)\b[^\)\]]*[\)\]]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Featured = new(
            @"\s+(feat\.?|ft\.?|featuring)\s+[^\(\[]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static HttpClient CreateClient()
        {
            // LRCLIB asks clients to say who they are; the name is all it needs
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Aviqualizer/1.0 (Windows desktop equaliser)");
            return http;
        }

        // ---------- lookup ----------

        public static async Task<LyricSheet> FetchAsync(string title, string artist, TimeSpan duration)
        {
            var sheet = new LyricSheet();
            if (string.IsNullOrWhiteSpace(title)) return sheet;

            int seconds = duration > TimeSpan.Zero ? (int)Math.Round(duration.TotalSeconds) : 0;
            string path = CachePath(title, artist, seconds);

            if (File.Exists(path))
            {
                Cached known = ReadCache(path);
                if (known != null) return FromCache(known);
            }

            List<(string Track, string Artist)> tries = Candidates(title, artist);

            Record hit = null;
            foreach ((string track, string name) in tries)
            {
                hit = await GetOneAsync(track, name, seconds);
                if (hit == null) continue;
                // a plain-only record is worth skipping if another candidate has timings
                if (hit.Synced.Length > 0 || hit.Instrumental) break;
                hit = null;
            }

            if (hit == null && tries.Count > 0)
                hit = BestMatch(await SearchAsync(tries[0].Track, tries[0].Artist), seconds);

            var cached = new Cached
            {
                Synced = hit?.Synced,
                Instrumental = hit?.Instrumental ?? false,
                Credit = hit == null ? string.Empty : hit.ArtistName + " · " + hit.TrackName
            };

            WriteCache(path, cached);

            sheet.Instrumental = cached.Instrumental;
            sheet.Credit = cached.Credit ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(cached.Synced))
                sheet.Lines.AddRange(Parse(cached.Synced).Lines);

            return sheet;
        }

        private static LyricSheet FromCache(Cached cached)
        {
            var sheet = new LyricSheet
            {
                Instrumental = cached.Instrumental,
                Credit = cached.Credit ?? string.Empty
            };

            if (!string.IsNullOrWhiteSpace(cached.Synced))
                sheet.Lines.AddRange(Parse(cached.Synced).Lines);

            return sheet;
        }

        private static async Task<Record> GetOneAsync(string track, string artist, int seconds)
        {
            string url = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(track);
            if (artist.Length > 0) url += "&artist_name=" + Uri.EscapeDataString(artist);
            if (seconds > 0) url += "&duration=" + seconds.ToString(CultureInfo.InvariantCulture);

            try
            {
                using HttpResponseMessage response = await Http.GetAsync(url);
                if (!response.IsSuccessStatusCode) return null;
                using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                return doc.RootElement.ValueKind == JsonValueKind.Object ? ToRecord(doc.RootElement) : null;
            }
            catch
            {
                // offline, throttled or a garbled answer: the panel says so and carries on
                return null;
            }
        }

        private static async Task<List<Record>> SearchAsync(string track, string artist)
        {
            var list = new List<Record>();
            string url = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(track);
            if (artist.Length > 0) url += "&artist_name=" + Uri.EscapeDataString(artist);

            try
            {
                using HttpResponseMessage response = await Http.GetAsync(url);
                if (!response.IsSuccessStatusCode) return list;
                using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
                foreach (JsonElement element in doc.RootElement.EnumerateArray())
                    list.Add(ToRecord(element));
            }
            catch
            {
                // same as above: an empty list just means nothing was found
            }

            return list;
        }

        private static Record ToRecord(JsonElement element)
        {
            string text = String(element, "syncedLyrics");
            return new Record
            {
                TrackName = String(element, "trackName"),
                ArtistName = String(element, "artistName"),
                Synced = text ?? string.Empty,
                Duration = Number(element, "duration"),
                Instrumental = Bool(element, "instrumental")
            };
        }

        private static string String(JsonElement element, string name)
            => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;

        private static double Number(JsonElement element, string name)
            => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
                ? value.GetDouble()
                : 0;

        private static bool Bool(JsonElement element, string name)
            => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

        /// <summary>
        /// The exact recording, or the closest one within six seconds: a live take or a
        /// radio edit runs to a different length and its timings would drift.
        /// </summary>
        private static Record BestMatch(List<Record> results, int seconds)
        {
            if (results.Count == 0) return null;

            Record best = null;
            double bestDelta = double.MaxValue;

            foreach (Record record in results)
            {
                if (record.Synced.Length == 0) continue;
                double delta = seconds > 0 ? Math.Abs(record.Duration - seconds) : 0;
                if (seconds > 0 && delta > 6) continue;
                if (delta >= bestDelta) continue;
                bestDelta = delta;
                best = record;
            }

            return best ?? results.FirstOrDefault(r => r.Instrumental);
        }

        // ---------- title clean-up ----------

        /// <summary>
        /// A media session hands over whatever the player shows: "Song (Official Video)",
        /// "Artist - Song" as the title and a channel name as the artist. Each cleaned
        /// variant is tried in turn, exact first.
        /// </summary>
        private static List<(string Track, string Artist)> Candidates(string title, string artist)
        {
            var list = new List<(string Track, string Artist)>();

            void Add(string track, string name)
            {
                track = (track ?? string.Empty).Trim(' ', '-', '\u2013', '\u2014', '.', ',');
                name = (name ?? string.Empty).Trim();
                if (track.Length == 0) return;
                if (list.Any(x => x.Track.Equals(track, StringComparison.OrdinalIgnoreCase)
                    && x.Artist.Equals(name, StringComparison.OrdinalIgnoreCase))) return;
                list.Add((track, name));
            }

            string cleanArtist = CleanArtist(artist);
            Add(CleanTitle(title), cleanArtist);

            int dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                string front = title.Substring(0, dash).Trim();
                string rest = title.Substring(dash + 3).Trim();

                // "Bill Withers - Ain't No Sunshine (Old Grey Whistle Test, 1972)"
                Add(CleanTitle(rest), front);
                Add(CleanTitle(Brackets.Replace(rest, string.Empty)), front);
                Add(CleanTitle(rest), cleanArtist);
            }

            // "Song (Official Video) (Remastered 2011)" → "Song"
            Add(Brackets.Replace(title, string.Empty), cleanArtist);
            Add(Brackets.Replace(title, string.Empty), string.Empty);

            return list;
        }

        private static string CleanTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return string.Empty;

            string clean = VideoWords.Replace(title, string.Empty);
            clean = Featured.Replace(clean, string.Empty);
            clean = Regex.Replace(clean, @"\s{2,}", " ").Trim();
            return clean;
        }

        private static string CleanArtist(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return string.Empty;

            string clean = Regex.Replace(artist, @"\s*-\s*Topic$", string.Empty,
                RegexOptions.IgnoreCase).Trim();
            clean = Regex.Replace(clean, @"\s*VEVO$", string.Empty, RegexOptions.IgnoreCase).Trim();
            clean = Featured.Replace(clean, string.Empty);
            return clean.Trim();
        }

        // ---------- LRC ----------

        /// <summary>
        /// Parses LRC text into sorted, timed lines. Lines may carry several timestamps
        /// (a repeated chorus), the file may shift itself with [offset:ms], and metadata
        /// tags like [ar:] carry no text, so they are dropped.
        /// </summary>
        public static LyricSheet Parse(string lrc)
        {
            var sheet = new LyricSheet();
            if (string.IsNullOrWhiteSpace(lrc)) return sheet;

            int offset = 0;
            Match tag = OffsetTag.Match(lrc);
            if (tag.Success) int.TryParse(tag.Groups[1].Value, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out offset);

            var lines = new List<LyricLine>();

            foreach (string raw in lrc.Replace("\r", string.Empty).Split('\n'))
            {
                MatchCollection stamps = Stamp.Matches(raw);
                if (stamps.Count == 0) continue;

                string text = Stamp.Replace(raw, string.Empty).Trim();
                if (text.Length == 0) continue;

                foreach (Match stamp in stamps)
                {
                    int minutes = int.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture);
                    int seconds = int.Parse(stamp.Groups[2].Value, CultureInfo.InvariantCulture);

                    int fraction = 0;
                    if (stamp.Groups[3].Success)
                    {
                        string digits = stamp.Groups[3].Value;
                        fraction = int.Parse(digits, CultureInfo.InvariantCulture);
                        if (digits.Length == 1) fraction *= 100;
                        else if (digits.Length == 2) fraction *= 10;
                        else if (digits.Length > 3) fraction /= (int)Math.Pow(10, digits.Length - 3);
                    }

                    long ms = minutes * 60000L + seconds * 1000L + fraction + offset;
                    if (ms < 0) ms = 0;

                    lines.Add(new LyricLine { Time = TimeSpan.FromMilliseconds(ms), Text = text });
                }
            }

            lines.Sort((a, b) => a.Time.CompareTo(b.Time));
            sheet.Lines.AddRange(lines);
            return sheet;
        }

        // ---------- cache ----------

        private static string CacheFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Aviqualizer", "lyrics");

        private static string CachePath(string title, string artist, int seconds)
        {
            string key = title.Trim().ToLowerInvariant() + "\n"
                + artist.Trim().ToLowerInvariant() + "\n"
                + seconds.ToString(CultureInfo.InvariantCulture);

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            return Path.Combine(CacheFolder, Convert.ToHexString(hash, 0, 8).ToLowerInvariant() + ".json");
        }

        private static Cached ReadCache(string path)
        {
            try
            {
                return JsonSerializer.Deserialize<Cached>(File.ReadAllText(path));
            }
            catch
            {
                return null;
            }
        }

        private static void WriteCache(string path, Cached cached)
        {
            try
            {
                Directory.CreateDirectory(CacheFolder);
                File.WriteAllText(path, JsonSerializer.Serialize(cached));
            }
            catch
            {
                // a read-only profile only costs a second request next time
            }
        }
    }
}
