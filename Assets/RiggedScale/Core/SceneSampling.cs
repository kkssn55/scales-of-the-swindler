using System;

namespace RiggedScale.Core
{
    // Pixel budget for the 3D scene only. Text, icons and pointer coordinates
    // stay in window pixels. Budget by area as well as by longest texture side
    // so rotating a tablet or using an ultrawide cannot multiply HDR storage.
    public readonly struct SceneSampling
    {
        public readonly int width, height, msaa, shadow;
        public readonly bool lens;
        public const int LowestStep = 4;

        SceneSampling(int w, int h, int samples, int map, bool optical)
        {
            width = w; height = h; msaa = samples; shadow = map; lens = optical;
        }

        public static SceneSampling Plan(int width, int height, int step, bool automatic,
            bool portrait, bool compact, int textureLimit)
        {
            int w = Math.Max(16, width), h = Math.Max(16, height);
            int limit = Math.Max(16, textureLimit);
            int level = Math.Min(LowestStep, Math.Max(0, step));
            double pixels = (double)w * h;
            // At 2:1 the final bilinear fetch lands on the centre of each
            // four-pixel block. Unlike MSAA this also samples the materials.
            double scale;
            int maxPixels = compact ? 1920 * 1080 : 2560 * 1440;
            int budget = maxPixels;
            int samples = 4, map = compact ? 1024 : 2048;
            bool lens = level <= 2;
            switch (level)
            {
                case 0:
                    scale = compact && automatic ? 1.25 : 2.0;
                    // Supersample smaller windows without reducing existing
                    // native 1080p handheld or 1440p desktop rendering.
                    if (automatic)
                        budget = Math.Max((int)Math.Min(pixels, maxPixels), compact ? 1600 * 900 : 2304 * 1296);
                    break;
                case 1:
                    scale = portrait ? (compact ? 1.25 : 2) : (compact ? 1 : 1.25);
                    budget = compact ? 1440 * 810 : 1920 * 1080;
                    break;
                case 2:
                    scale = .82; map = 1024;
                    if (automatic) budget = compact ? 1280 * 720 : 1920 * 1080;
                    break;
                case 3:
                    scale = compact ? .60 : .72; map = 1024;
                    if (automatic) budget = compact ? 1280 * 720 : 1600 * 900;
                    break;
                default:
                    scale = .55; map = 768;
                    if (automatic) budget = 1280 * 720;
                    break;
            }

            if (level >= 2)
            {
                if (!automatic)
                {
                    // Preserve an explicit battery-saver choice and the
                    // unattended transition frames of the stills exporter.
                    scale = level == LowestStep ? .46 : level == 3 ? .58 : .66;
                    samples = 2;
                }
                else if (portrait)
                {
                    // Only the cover and the conversation cut can use this
                    // budget. Slow renderers keep the scene while typing.
                    scale = compact ? 1.25 : 2;
                    budget = compact || level == LowestStep ? 1280 * 720 : 1600 * 900;
                    map = 1024;
                }
                else
                {
                    // An adaptive step should not turn a 640x360 table into
                    // a 294x166 image. Keep at least native size up to the
                    // corresponding pixel floor, then follow the frame budget.
                    int floor = level == LowestStep ? 800 * 450 :
                        compact ? 960 * 540 : level == 3 ? 1280 * 720 : 1600 * 900;
                    scale = Math.Max(scale, Math.Min(1, Math.Sqrt(floor / pixels)));
                    if (compact) samples = 2;
                }
            }

            scale = Math.Min(scale, Math.Min(Math.Sqrt(budget / pixels), (double)limit / Math.Max(w, h)));
            int x = Math.Max(16, (int)Math.Round(w * scale));
            int y = Math.Max(16, (int)Math.Round(h * scale));
            if (automatic && (long)x * y <= 512L * 1024) samples = 4;
            return new SceneSampling(x, y, samples, Math.Min(map, limit), lens);
        }
    }
}
