using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class IconGen
{
    static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);
        BuildIcon(Path.Combine(outDir, "app.ico"), false);
        BuildIcon(Path.Combine(outDir, "setup.ico"), true);
        Console.WriteLine("Icons generated successfully.");
    }

    static void BuildIcon(string path, bool isSetup)
    {
        int[] sizes = new int[] { 16, 32, 48, 64, 256 };
        List<byte[]> pngBuffers = new List<byte[]>();

        foreach (int sz in sizes)
        {
            using (Bitmap bmp = RenderNoteBitmap(sz, isSetup))
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                pngBuffers.Add(ms.ToArray());
            }
        }

        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            // ICONDIR
            bw.Write((ushort)0); // reserved
            bw.Write((ushort)1); // type = 1 (ICO)
            bw.Write((ushort)sizes.Length);

            int offset = 6 + (16 * sizes.Length);
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                byte dim = sz >= 256 ? (byte)0 : (byte)sz;
                bw.Write(dim);                  // width
                bw.Write(dim);                  // height
                bw.Write((byte)0);              // palette
                bw.Write((byte)0);              // reserved
                bw.Write((ushort)1);            // color planes
                bw.Write((ushort)32);           // bits per pixel
                bw.Write(pngBuffers[i].Length); // data size
                bw.Write(offset);               // data offset
                offset += pngBuffers[i].Length;
            }

            for (int i = 0; i < pngBuffers.Count; i++)
            {
                bw.Write(pngBuffers[i]);
            }
        }
    }

    static Bitmap RenderNoteBitmap(int size, bool isSetup)
    {
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float pad = size * 0.08f;
            float w = size - pad * 2f;
            float h = size - pad * 2f;
            float r = size * 0.16f;
            float fold = size * 0.22f;

            // Soft shadow
            using (GraphicsPath shadowPath = RoundedNotePath(pad, pad + size * 0.03f, w, h, r, fold))
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(42, 60, 45, 25)))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            // Main cream body
            using (GraphicsPath bodyPath = RoundedNotePath(pad, pad, w, h, r, fold))
            using (LinearGradientBrush bodyBrush = new LinearGradientBrush(
                new PointF(pad, pad),
                new PointF(pad, pad + h),
                Color.FromArgb(255, 252, 249, 242),
                Color.FromArgb(255, 243, 236, 221)))
            {
                g.FillPath(bodyBrush, bodyPath);

                // Top warm header accent strip
                g.SetClip(bodyPath);
                using (SolidBrush headerBrush = new SolidBrush(Color.FromArgb(255, 229, 217, 196)))
                {
                    g.FillRectangle(headerBrush, pad, pad, w, h * 0.22f);
                }
                g.ResetClip();

                using (Pen borderPen = new Pen(Color.FromArgb(255, 190, 173, 146), Math.Max(1f, size * 0.035f)))
                {
                    g.DrawPath(borderPen, bodyPath);
                }
            }

            // Folded bottom-right corner
            PointF p1 = new PointF(pad + w - fold, pad + h);
            PointF p2 = new PointF(pad + w, pad + h - fold);
            PointF p3 = new PointF(pad + w - fold, pad + h - fold + size * 0.02f);
            using (GraphicsPath foldPath = new GraphicsPath())
            {
                foldPath.AddPolygon(new PointF[] { p1, p2, p3 });
                using (SolidBrush foldBrush = new SolidBrush(Color.FromArgb(255, 222, 208, 184)))
                {
                    g.FillPath(foldBrush, foldPath);
                }
                using (Pen foldPen = new Pen(Color.FromArgb(255, 190, 173, 146), Math.Max(1f, size * 0.03f)))
                {
                    g.DrawPath(foldPen, foldPath);
                }
            }

            // Content lines on the sticky note
            float lineThickness = Math.Max(1.3f, size * 0.065f);
            using (Pen linePen = new Pen(Color.FromArgb(220, 112, 96, 76), lineThickness))
            {
                linePen.StartCap = LineCap.Round;
                linePen.EndCap = LineCap.Round;

                float x1 = pad + w * 0.20f;
                float y1 = pad + h * 0.40f;
                float y2 = pad + h * 0.57f;
                float y3 = pad + h * 0.74f;

                g.DrawLine(linePen, x1, y1, pad + w * 0.78f, y1);
                g.DrawLine(linePen, x1, y2, pad + w * 0.70f, y2);
                g.DrawLine(linePen, x1, y3, pad + w * 0.52f, y3);
            }

            // Setup badge (clean sage green download/install arrow circle)
            if (isSetup)
            {
                float bSize = size * 0.42f;
                float bx = size - bSize - size * 0.02f;
                float by = size - bSize - size * 0.02f;
                using (SolidBrush badgeBg = new SolidBrush(Color.FromArgb(255, 98, 134, 96)))
                using (Pen badgeBorder = new Pen(Color.FromArgb(255, 252, 249, 242), Math.Max(1f, size * 0.045f)))
                {
                    g.FillEllipse(badgeBg, bx, by, bSize, bSize);
                    g.DrawEllipse(badgeBorder, bx, by, bSize, bSize);
                }

                using (Pen arrowPen = new Pen(Color.FromArgb(255, 252, 249, 242), Math.Max(1.4f, size * 0.065f)))
                {
                    arrowPen.StartCap = LineCap.Round;
                    arrowPen.EndCap = LineCap.Round;
                    arrowPen.LineJoin = LineJoin.Round;
                    float cx = bx + bSize * 0.5f;
                    float topY = by + bSize * 0.26f;
                    float botY = by + bSize * 0.72f;
                    float wing = bSize * 0.20f;
                    g.DrawLine(arrowPen, cx, topY, cx, botY);
                    g.DrawLine(arrowPen, cx - wing, botY - wing, cx, botY);
                    g.DrawLine(arrowPen, cx + wing, botY - wing, cx, botY);
                }
            }
        }
        return bmp;
    }

    static GraphicsPath RoundedNotePath(float x, float y, float w, float h, float r, float fold)
    {
        GraphicsPath path = new GraphicsPath();
        float d = r * 2f;
        // Top-left
        path.AddArc(x, y, d, d, 180, 90);
        // Top-right
        path.AddArc(x + w - d, y, d, d, 270, 90);
        // Right side down to fold
        path.AddLine(x + w, y + r, x + w, y + h - fold);
        // Diagonal fold to bottom
        path.AddLine(x + w, y + h - fold, x + w - fold, y + h);
        // Bottom-left
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
