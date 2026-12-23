using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace WashingVR.Quest;

// Adapted from USC VR's Quest/Romaji.java. Only the library worker needs the
// dictionary. Keep the resulting aliases on the chart, never in its display name.
sealed class Romaji
{
    string[] buckets;
    static readonly Dictionary<string,string> Sounds = Syllables();

    static Dictionary<string,string> Syllables()
    {
        var result = new Dictionary<string,string>();
        foreach (string row in new[] {
            "アイウエオ a i u e o","ァィゥェォ a i u e o","カキクケコ ka ki ku ke ko",
            "ガギグゲゴ ga gi gu ge go","サシスセソ sa shi su se so","ザジズゼゾ za ji zu ze zo",
            "タチツテト ta chi tsu te to","ダヂヅデド da ji zu de do","ナニヌネノ na ni nu ne no",
            "ハヒフヘホ ha hi fu he ho","バビブベボ ba bi bu be bo","パピプペポ pa pi pu pe po",
            "マミムメモ ma mi mu me mo","ヤユヨャュョ ya yu yo ya yu yo","ラリルレロ ra ri ru re ro",
            "ワヰヱヲンヴヵヶヮ wa i e wo n vu ka ke wa" })
        {
            var parts = row.Split(' ');
            for (int i=0;i<parts[0].Length;i++) result[parts[0][i].ToString()] = parts[i+1];
        }
        foreach (var pair in "キky ギgy シsh ジj チch ヂj ニny ヒhy ビby ピpy ミmy リry".Split(' '))
            for (int i=0;i<4;i++) result[pair[..1]+"ャュョェ"[i]] = pair[1..]+"auoe"[i];
        foreach (var pair in ("ファfa フィfi フェfe フォfo フュfyu ティti ディdi トゥtu ドゥdu " +
            "ウィwi ウェwe ウォwo ヴァva ヴィvi ヴェve ヴォvo ヴュvyu ツァtsa ツェtse ツォtso イェye").Split(' '))
            result[pair[..2]] = pair[2..];
        return result;
    }

    static string[] Load()
    {
        // UniDic rows are grouped by initial kanji, longest match first.
        var index = new string[65536];
        using var compressed = new MemoryStream(Platform.Asset("readings.tsv.gz"));
        using var reader = new StreamReader(new GZipStream(compressed,CompressionMode.Decompress));
        var group = new StringBuilder();
        char first = default;
        while (reader.ReadLine() is string row)
        {
            if (row[0]!=first)
            {
                if (group.Length!=0) index[first] = group.ToString();
                first = row[0];
                group.Clear();
            }
            group.Append(row).Append('\n');
        }
        index[first] = group.ToString();
        return index;
    }

    static string Latin(string kana)
    {
        var text = new StringBuilder();
        bool repeat = false;
        for (int i=0;i<kana.Length;i++)
        {
            char c = kana[i];
            if (c=='ッ') { repeat=true; continue; }
            if (c=='ー' && text.Length>0)
            {
                char last = text[^1];
                if ("aeiou".Contains(last)) text.Append(last);
                continue;
            }
            if (i+1<kana.Length && Sounds.TryGetValue(kana.Substring(i,2),out var sound)) i++;
            else sound = Sounds.GetValueOrDefault(c.ToString());
            if (sound!=null)
            {
                if (repeat) text.Append(sound.StartsWith("ch",StringComparison.Ordinal) ? 't' : sound[0]);
                text.Append(sound);
            }
            else if (char.IsAsciiLetterOrDigit(c)) text.Append(c);
            repeat = false;
        }
        return text.ToString().ToLowerInvariant();
    }

    public string Index(params string[] fields)
    {
        var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string value in fields)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            string text = value.Normalize(NormalizationForm.FormKC);
            if (!terms.Add(text)) continue;
            terms.Add(text.Replace(" ",""));
            if (text.All(char.IsAscii)) continue;
            var readings = new List<StringBuilder> { new() };
            for (int i=0;i<text.Length;)
            {
                char c = text[i];
                if (c is >= '一' and <= '鿿') buckets ??= Load();
                string kana = (c is >= 'ぁ' and <= 'ゖ' ? (char)(c+96) : c).ToString();
                string other = c=='は' ? "ワ" : c=='を' ? "オ" : null;
                int length = 1;
                if (buckets?[c] is string bucket)
                {
                    foreach (var range in bucket.AsSpan().Split('\n'))
                    {
                        var row = bucket.AsSpan()[range];
                        if (row.IsEmpty) break;
                        int tab = row.IndexOf('\t');
                        if (!text.AsSpan(i).StartsWith(row[..tab],StringComparison.Ordinal)) continue;
                        length = tab;
                        var variants = row[(tab+1)..].ToString().Split('\t');
                        kana = variants[0];
                        if (variants.Length>1) other=variants[1];
                        break;
                    }
                }
                // Limit alternate readings for titles with many ambiguous words.
                var alternate = other!=null && readings.Count<6 ? new StringBuilder(readings[0].ToString()).Append(other) : null;
                foreach (var reading in readings) reading.Append(kana);
                if (alternate!=null) readings.Add(alternate);
                i+=length;
            }
            foreach (var reading in readings)
            {
                string word = Latin(reading.ToString());
                terms.Add(word);
                terms.Add(word.Replace("ou","o").Replace("oo","o").Replace("uu","u")
                    .Replace("aa","a").Replace("ee","e").Replace("ii","i"));
            }
        }
        return string.Join(' ',terms);
    }
}
