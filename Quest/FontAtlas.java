import java.awt.*;
import java.awt.font.GlyphVector;
import java.awt.image.BufferedImage;
import java.awt.image.DataBufferByte;
import java.io.*;
import java.util.zip.Deflater;

// Bake the menu glyphs with the build JDK. The APK needs no font rasterizer.
class FontAtlas {
    // Compress cells independently so even a large library needs just the visible glyphs in VRAM.
    static void titles(Font font, String path) throws IOException {
        BufferedImage cell = new BufferedImage(96, 96, BufferedImage.TYPE_BYTE_GRAY);
        Graphics2D g = cell.createGraphics();
        g.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g.setBackground(Color.BLACK);
        g.setColor(Color.WHITE);
        Deflater zip = new Deflater(Deflater.BEST_SPEED, true);
        byte[] block = new byte[10000];
        try (DataOutputStream out = new DataOutputStream(new BufferedOutputStream(new FileOutputStream(path)))) {
            for (int code = 128; code <= Character.MAX_VALUE; code++) {
                char c = (char)code;
                if (Character.isISOControl(c) || !font.canDisplay(c)) continue;
                GlyphVector glyph = font.createGlyphVector(g.getFontRenderContext(), new char[]{c});
                g.clearRect(0, 0, 96, 96);
                g.fill(glyph.getOutline(8, 69));
                zip.reset();
                zip.setInput(((DataBufferByte)cell.getRaster().getDataBuffer()).getData());
                zip.finish();
                int n = zip.deflate(block);
                if (!zip.finished()) throw new IOException("Glyph too large");
                out.writeChar(c);
                out.writeByte(Math.round(glyph.getGlyphMetrics(0).getAdvanceX()));
                out.writeShort(n);
                out.write(block, 0, n);
            }
        }
        zip.end();
        g.dispose();
    }

    public static void main(String[] args) throws Exception {
        Font font = Font.createFont(Font.TRUETYPE_FONT, new File(args[1])).deriveFont(68f);
        if (args.length == 3) { titles(font, args[0]); return; }
        BufferedImage atlas = new BufferedImage(16*96, 6*96, BufferedImage.TYPE_BYTE_GRAY);
        Graphics2D g = atlas.createGraphics();
        g.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g.setColor(Color.WHITE);
        g.setStroke(new BasicStroke(0.65f, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
        try (FileOutputStream out = new FileOutputStream(args[0])) {
            for (int i = 0; i < 96; i++) {
                GlyphVector glyph = font.createGlyphVector(g.getFontRenderContext(), new char[]{i == 95 ? (char)0x2026 : (char)(32+i)});
                Shape shape = glyph.getOutline((i%16)*96+8, (i/16)*96+69);
                g.fill(shape);
                g.draw(shape);
                out.write(Math.round(glyph.getGlyphMetrics(0).getAdvanceX()));
            }
            out.write(((DataBufferByte)atlas.getRaster().getDataBuffer()).getData());
        }
        g.dispose();
    }
}
