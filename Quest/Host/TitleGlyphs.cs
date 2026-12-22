using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace WashingVR.Quest;

// The two menu faces occupy rows 0–11. Rows 12–19 are a cache shared by every label.
sealed class TitleGlyphs
{
    readonly Dictionary<char, (int offset, int count, byte width)> index = new();
    readonly Dictionary<char,int> slots = new();
    readonly char[] cells = new char[128];
    readonly long[] used = new long[128];
    readonly byte[] pixels = new byte[96*96];
    readonly Lazy<byte[]> atlas;
    public long Frame;

    public TitleGlyphs() => atlas = new Lazy<byte[]>(ReadIndex);
    public void Open() => _ = atlas.Value;

    byte[] ReadIndex()
    {
        byte[] data = Platform.Asset("titles.bin");
        for (int i=0; i<data.Length;)
        {
            char c = (char)BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i));
            int count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i+3));
            index.Add(c,(i+5,count,data[i+2]));
            i += 5+count;
        }
        return data;
    }

    public (int cell,int advance) Lookup(char c,byte[] font,bool small)
    {
        int glyph = c == '…' ? 95 : c-32;
        if (c != '…' && c >= 128)
        {
            byte[] data = atlas.Value;
            if (index.TryGetValue(c,out var entry))
            {
                if (!slots.TryGetValue(c,out int slot))
                {
                    slot = 0;
                    for (int i=1;i<cells.Length;i++)
                        if (used[i]<used[slot]) slot=i;
                    slots.Remove(cells[slot]);
                    cells[slot]=c;
                    slots[c]=slot;
                    using var source = new MemoryStream(data,entry.offset,entry.count);
                    using var decoder = new DeflateStream(source,CompressionMode.Decompress);
                    decoder.ReadExactly(pixels);
                    Platform.Glyph(slot,pixels);
                }
                used[slot]=Frame;
                return (192+slot,entry.width);
            }
        }
        if ((uint)glyph >= 96 || c == 127) glyph = '?'-32;
        return (glyph+(small ? 96 : 0),font[glyph]);
    }
}
