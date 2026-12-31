using System;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// I disegni di pedine e tavole come funzioni pure: per un punto (x, y tra -1 e 1, y verso l'alto) quanto pesa la tinta del disegno, da 0 a 1.
    /// Forme piatte e poche: devono leggersi anche a 40 pixel. Nessuna dipendenza da Unity.
    /// </summary>
    public static class Motifs
    {
        static double Len(double x, double y) { return Math.Sqrt(x * x + y * y); }
        static double Mod(double a, double n) { return a - n * Math.Floor(a / n); }
        static bool Box(double x, double y, double cx, double cy, double w, double h) { return Math.Abs(x - cx) < w && Math.Abs(y - cy) < h; }
        static double Hash(int a, int b) { double v = Math.Sin(a * 127.1 + b * 311.7) * 43758.5453; return v - Math.Floor(v); }

        /// <summary>Distanza dal segmento a-b.</summary>
        static double Seg(double x, double y, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, t = ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0, Math.Min(1, t));
            return Len(x - ax - t * dx, y - ay - t * dy);
        }
        static bool Poly(double x, double y, params double[] p)
        {
            bool inside = false; int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
                if (p[i * 2 + 1] > y != p[j * 2 + 1] > y && x < (p[j * 2] - p[i * 2]) * (y - p[i * 2 + 1]) / (p[j * 2 + 1] - p[i * 2 + 1]) + p[i * 2]) inside = !inside;
            return inside;
        }
        static bool Tips(double x, double y, int n, double outer, double inner)
        {
            double a = Mod(Math.Atan2(x, y), 2 * Math.PI / n), h = Math.PI / n, d = Len(x, y); if (a > h) a = 2 * h - a;
            double px = d * Math.Cos(a), py = d * Math.Sin(a), qx = inner * Math.Cos(h), qy = inner * Math.Sin(h);
            return (qx - outer) * py - qy * (px - outer) > 0;                                  // dentro il lato tra punta e rientranza
        }
        static bool Petals(double x, double y, int n, double reach, double fat)
        {
            double a = Mod(Math.Atan2(x, y) + Math.PI / n, 2 * Math.PI / n) - Math.PI / n, d = Len(x, y);
            double u = d * Math.Cos(a) - reach * 0.56, v = d * Math.Sin(a);
            return u * u / (reach * reach * 0.19) + v * v / (fat * fat) < 1;
        }
        static bool Seigaiha(double x, double y, double r, double line)
        {
            for (int row = (int)Math.Floor(y / (r * 0.5)) - 2; row <= Math.Floor(y / (r * 0.5)) + 1; row++)
            {
                double cy = row * r * 0.5, off = Mod(row, 2) * r, dx = Mod(x + off + r, 2 * r) - r, d = Len(dx, y - cy);
                if (d >= r || y < cy) continue;
                return Mod(d, r / 2) > r / 2 - line;
            }
            return false;
        }

        public static double At(Motif m, double x, double y)
        {
            double d = Len(x, y), a = Math.Atan2(x, y);
            switch (m)
            {
                case Motif.Gloss: { double hx = x + 0.2, hy = y - 0.42; return Math.Max(0, 1 - (hx * hx * 3.2 + hy * hy * 13)) * 0.8; }
                case Motif.Dots: { double r = Math.Round(y / 0.34), ox = Mod(r, 2) * 0.2, gx = Mod(x + ox + 0.2, 0.4) - 0.2; return Len(gx, y - r * 0.34) < 0.09 ? 1 : 0; }
                case Motif.Stripes: return Mod(y + 0.13, 0.52) < 0.26 ? 1 : 0;
                case Motif.Half: return y < 0.16 * Math.Sin(x * Math.PI) ? 1 : 0;
                case Motif.Flower:
                    if (d < 0.1) return 0;
                    return Petals(x, y, 5, 0.66, 0.2) && !(Len(x - Math.Sin(Math.Round(a / (Math.PI * 0.4)) * Math.PI * 0.4) * 0.7, y - Math.Cos(Math.Round(a / (Math.PI * 0.4)) * Math.PI * 0.4) * 0.7) < 0.09) ? 1 : 0;
                case Motif.Checker: return Mod(Math.Floor(x / 0.4) + Math.Floor(y / 0.4), 2) < 1 ? 1 : 0;
                case Motif.Waves: return Seigaiha(x, y, 0.5, 0.07) ? 1 : 0;
                case Motif.Bamboo:
                    {
                        double c = Mod(x + 0.25, 0.5) - 0.25, k = Math.Round(x / 0.5), node = Mod(y + k * 0.37, 1.0);
                        return Math.Abs(c) < 0.16 && node > 0.06 ? 1 : 0;
                    }
                case Motif.Moon: return d < 0.6 && Len(x - 0.24, y - 0.14) > 0.5 ? 1 : 0;
                case Motif.Sun: return d < 0.3 || (d > 0.4 && d < 0.7 && Math.Abs(Mod(a, Math.PI / 6) - Math.PI / 12) > 0.15) ? 1 : 0;
                case Motif.Hex:
                    {
                        double s = 0.34, w = s * Math.Sqrt(3), best = 9, second = 9; int r0 = (int)Math.Round(y / (1.5 * s));
                        for (int r = r0 - 1; r <= r0 + 1; r++)
                        {
                            double off = Mod(r, 2) * w / 2, cx = Math.Round((x - off) / w) * w + off;
                            for (int k = -1; k <= 1; k++) { double e = Len(x - cx - k * w, y - r * 1.5 * s); if (e < best) { second = best; best = e; } else if (e < second) second = e; }
                        }
                        return second - best < 0.09 ? 1 : 0;
                    }
                case Motif.Snow:
                    {
                        double b = Mod(a + Math.PI / 6, Math.PI / 3) - Math.PI / 6, u = d * Math.Cos(b), v = Math.Abs(d * Math.Sin(b));
                        return (v < 0.05 && u < 0.72) || Seg(u, v, 0.36, 0, 0.54, 0.18) < 0.045 ? 1 : 0;
                    }
                case Motif.Pinwheel: return d < 0.74 && Mod(a - d * 0.9, Math.PI / 2) < Math.PI / 4 ? 1 : 0;
                case Motif.Scales: { double row = Math.Floor(y / 0.42), v = y / 0.42 - row, u = Mod(x / 0.48 + Mod(row, 2) * 0.5 + 0.5, 1) - 0.5; return Math.Abs(u) * 2 < 1 - v ? 1 : 0; }
                case Motif.Rings: return Mod(d + 0.06, 0.3) < 0.12 && d < 0.8 ? 1 : 0;
                case Motif.Star: return Tips(x, y, 5, 0.68, 0.29) ? 1 : 0;
                case Motif.Marble:
                    {
                        double w = y * 1.9 + x * 1.3 + 0.55 * Math.Sin(x * 3.1 + 1.2) + 0.32 * Math.Sin(y * 5.3 - x * 2.2) + 0.13 * Math.Sin(x * 11 + y * 7);
                        double v = Math.Abs(Mod(w, 1.15) - 0.575); return v < 0.045 ? 1 : v < 0.2 ? (0.2 - v) * 2.2 : 0;
                    }
                case Motif.Coin: return (d > 0.68 && d < 0.76) || (d < 0.5 && !(Math.Abs(x) < 0.19 && Math.Abs(y) < 0.19)) ? 1 : 0;
                case Motif.Cracks:
                    {
                        double c = Math.Min(Seg(x, y, -1, 0.42, -0.34, 0.2), Seg(x, y, -0.34, 0.2, 0.06, 0.34));
                        c = Math.Min(c, Math.Min(Seg(x, y, 0.06, 0.34, 0.3, 1), Seg(x, y, -0.34, 0.2, -0.18, -0.3)));
                        c = Math.Min(c, Math.Min(Seg(x, y, -0.18, -0.3, 0.42, -0.42), Seg(x, y, -0.18, -0.3, -0.42, -1)));
                        c = Math.Min(c, Math.Min(Seg(x, y, 0.42, -0.42, 1, -0.2), Seg(x, y, 0.06, 0.34, 0.42, -0.42)));
                        return c < 0.036 ? 1 : 0;
                    }
                case Motif.Chrysanthemum: return d < 0.13 || Petals(x, y, 16, 0.78, 0.085) && d > 0.2 ? 1 : 0;

                case Motif.Pebble:
                    {
                        int gx = (int)Math.Floor(x / 0.3), gy = (int)Math.Floor(y / 0.3);
                        for (int i = gx - 1; i <= gx + 1; i++) for (int j = gy - 1; j <= gy + 1; j++)
                            if (Len(x - (i + 0.2 + 0.6 * Hash(i, j)) * 0.3, y - (j + 0.2 + 0.6 * Hash(j + 9, i)) * 0.3) < 0.025 + 0.05 * Hash(i + 5, j + 3)) return 1;
                        return 0;
                    }
                case Motif.Mountain:
                    {
                        double top = 0.46 - Math.Abs(x) * 1.15 + (Math.Abs(x) < 0.1 ? Math.Abs(x) * 1.15 - 0.115 : 0);
                        if (y > top) return 0;
                        return y > 0.02 + 0.09 * Math.Abs(Mod(x * 5 + 0.5, 1) * 2 - 1) ? 1 : y > -0.45 ? 0.22 : 0;
                    }
                case Motif.Bolt: return Poly(x, y, 0.16, 0.74, -0.46, -0.08, -0.06, -0.08, -0.18, -0.74, 0.46, 0.14, 0.06, 0.14) ? 1 : 0;
                case Motif.Gate:
                    return Box(x, y, 0, 0.46 + 0.1 * x * x, 0.68, 0.075) || Box(x, y, 0, 0.17, 0.5, 0.05) || Box(x, y, -0.33, -0.08, 0.065, 0.5) || Box(x, y, 0.33, -0.08, 0.065, 0.5) || Box(x, y, 0, 0.3, 0.05, 0.12) ? 1 : 0;
                case Motif.Crown: return Poly(x, y, -0.56, 0.36, -0.28, 0.06, 0, 0.52, 0.28, 0.06, 0.56, 0.36, 0.44, -0.24, -0.44, -0.24) || Box(x, y, 0, -0.39, 0.44, 0.065) ? 1 : 0;
                case Motif.Cross: { double u = Math.Abs(x + y) * 0.7071, v = Math.Abs(x - y) * 0.7071; return Math.Max(u, v) < 0.62 && Math.Min(u, v) < 0.14 ? 1 : 0; }
                case Motif.Lattice: return Math.Abs(Mod(x + 0.25, 0.5) - 0.25) < 0.04 || Math.Abs(Mod(y + 0.18, 0.36) - 0.18) < 0.04 ? 1 : 0;
                case Motif.Eye: { bool lid = Len(x, y + 0.42) < 0.82 && Len(x, y - 0.42) < 0.82; return lid && (d > 0.27 || d < 0.12) ? 1 : 0; }
                case Motif.Spiral: return d < 0.74 && Mod(d / 0.27 - a / (2 * Math.PI), 1) < 0.42 ? 1 : 0;
                case Motif.Facets:
                    {
                        if (!Poly(x, y, -0.36, 0.44, 0.36, 0.44, 0.66, 0.12, 0, -0.62, -0.66, 0.12)) return 0;
                        if (Math.Abs(y - 0.12) < 0.025 || Seg(x, y, -0.24, 0.12, 0, -0.62) < 0.025 || Seg(x, y, 0.24, 0.12, 0, -0.62) < 0.025) return 0;
                        return Math.Abs(x) < 0.24 * Math.Min(1, (y + 0.62) / 0.74) ? 1 : 0.7;
                    }
                case Motif.Spark: return Tips(x, y, 4, 0.76, 0.24) ? 1 : 0;
                case Motif.Comet:
                    {
                        if (Len(x + 0.26, y + 0.26) < 0.24) return 1;
                        double u = (x + y) / Math.Sqrt(2) + 0.37, v = Math.Abs(x - y) / Math.Sqrt(2);
                        return u > 0 && u < 1.05 && v < 0.24 * (1 - u / 1.05) ? 0.65 : 0;
                    }
                case Motif.Links: { double l = Len(x + 0.24, y), r = Len(x - 0.24, y); return (l < 0.42 && l > 0.29) || (r < 0.42 && r > 0.29) ? 1 : 0; }
                case Motif.Clover:
                    return Len(Math.Abs(x) - 0.25, Math.Abs(y) - 0.25) < 0.27 && Math.Min(Math.Abs(x), Math.Abs(y)) > 0.03 ? 1 : 0;
                case Motif.Hourglass: return (Math.Abs(y) < 0.5 && Math.Abs(x) < 0.05 + Math.Abs(y) * 0.72) || Box(x, y, 0, 0.58, 0.48, 0.05) || Box(x, y, 0, -0.58, 0.48, 0.05) ? 1 : 0;
                case Motif.Heart: { double hx = x / 0.56, hy = (y + 0.02) / 0.56, k = hx * hx + hy * hy - 1; return k * k * k - hx * hx * hy * hy * hy < 0 ? 1 : 0; }
                case Motif.Flame:
                    {
                        double k = (y + 0.66) / 1.4; if (k < 0 || k > 1) return 0;
                        double w = 0.98 * Math.Sqrt(k) * Math.Pow(1 - k, 0.9), mid = 0.13 * Math.Sin(k * 5.2);
                        double j = (y + 0.56) / 0.62, wi = j > 0 && j < 1 ? 0.5 * Math.Sqrt(j) * (1 - j) : 0;
                        return Math.Abs(x - mid) < w && Math.Abs(x - 0.03) > wi ? 1 : 0;
                    }
                case Motif.Eclipse: return d < 0.66 && Len(x + 0.05, y + 0.05) > 0.54 ? 1 : 0;
                case Motif.Slash: return Math.Abs(x - y) < 0.24 || Math.Abs(Math.Abs(x - y) - 0.44) < 0.06 ? 1 : 0;
                case Motif.Arrow: return Poly(x, y, 0, -0.7, 0.54, -0.08, 0.2, -0.08, 0.2, 0.6, -0.2, 0.6, -0.2, -0.08, -0.54, -0.08) ? 1 : 0;
                case Motif.Twins: return Len(x + 0.3, y) < 0.24 || (Len(x - 0.3, y) < 0.24 && Len(x - 0.3, y) > 0.13) ? 1 : 0;

                // solo tavole
                case Motif.Grain: return 0.5 + 0.5 * Math.Sin(y * 26 + 2.2 * Math.Sin(x * 2.1 + y * 1.7) + 0.8 * Math.Sin(x * 5));
                case Motif.Weave: { double u = Mod(x, 0.24), v = Mod(y, 0.24); return (Mod(Math.Floor(x / 0.24) + Math.Floor(y / 0.24), 2) < 1 ? Mod(u, 0.08) < 0.03 : Mod(v, 0.08) < 0.03) ? 1 : 0; }
                case Motif.Sky:
                    {
                        int gx = (int)Math.Floor(x / 0.5), gy = (int)Math.Floor(y / 0.5);
                        double sx = (gx + 0.15 + 0.7 * Hash(gx + 40, gy)) * 0.5, sy = (gy + 0.15 + 0.7 * Hash(gy + 70, gx)) * 0.5;
                        return Len(x - sx, y - sy) < 0.012 + 0.03 * Hash(gx + 11, gy + 23) ? 1 : 0;
                    }
                default: return 0;
            }
        }

        /// <summary>Media su una griglia 3x3 dentro il pixel: bordi morbidi senza conoscere la forma.</summary>
        public static double Smooth(Motif m, double x, double y, double pixel)
        {
            if (m == Motif.Plain) return 0;
            if (m == Motif.Gloss || m == Motif.Grain) return At(m, x, y);
            double s = 0;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) s += At(m, x + i * pixel / 3, y + j * pixel / 3);
            return s / 9;
        }

        // ---- colori ----

        static double Ch(int rgb, int shift) { return ((rgb >> shift) & 255) / 255.0; }
        /// <summary>Tinta del disegno: quella scelta, oppure il fondo schiarito quanto basta a leggersi.</summary>
        static double Mix(int main, int accent, int shift, double k)
        {
            double b = Ch(main, shift), t = accent >= 0 ? Ch(accent, shift) : b + (1 - b) * 0.36;
            return b + (t - b) * k;
        }

        /// <summary>Un punto di pedina (rosso, verde, blu, alfa). `rim`: anello vicino al bordo, il segno dell'avversario per chi non distingue i colori.</summary>
        public static void Disc(Motif m, int main, int accent, bool rim, double x, double y, double pixel, double[] rgba)
        {
            double d = Len(x, y), k = d > 1 ? 0 : Smooth(m, x, y, pixel), ring = rim ? 0.55 : 0;
            if (rim) ring *= Math.Max(0, Math.Min(1, (0.035 - Math.Abs(d - 0.87)) / pixel + 0.5));
            if (rim && d > 0.8) k = 0;                                                         // il disegno si ferma prima dell'anello
            for (int c = 0; c < 3; c++) { double v = Mix(main, accent, 16 - 8 * c, k); rgba[c] = v + (1 - v) * ring; }
            rgba[3] = Math.Max(0, Math.Min(1, (1 - d) / pixel));
        }

        /// <summary>Tinta della faccia di una tavola: il disegno resta sottovoce.</summary>
        public static double Face(Motif m, int main, int accent, int channel, double k)
        {
            double b = Ch(main, 16 - 8 * channel);
            double t = accent >= 0 ? Ch(accent, 16 - 8 * channel) : b + (1 - b) * 0.16;
            return b + (t - b) * k;
        }
    }
}
