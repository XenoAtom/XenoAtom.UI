// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.UI;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>The picture that a chat or a social network shows beside a link to the website: the banner of the gallery on white, and an app in front of its bands.</summary>
internal static class LinkPreview
{
    private static readonly Size32 s_size = new(1200, 630);

    /// <summary>Gets the file. It is a PNG, because not everybody who shows links reads WebP.</summary>
    public static string GetFile(string site) => Path.Join(site, "img", "link-preview.png");

    public static Bitmap Draw()
    {
        const double Scale = .9;
        const double Radius = 12;
        var app = DrawApp(Scale);
        var place = RectF64.FromSize((s_size.Width - app.Width) / 2.0, 318, app.Width, app.Height);

        var frame = new PictureRecorder();
        frame.FillRect(RectF64.FromSize(0, 0, s_size.Width, s_size.Height), Color.FromSrgb(255, 255, 255));
        var shape = BannerShape.Find(s_size.Width);
        using (frame.Layer(new LayerOptions { Blur = BannerShape.ShadowBlur, Opacity = BannerColors.Light.Shadow }))
        {
            frame.Stroke(shape.CreateShadow(out var width), new Stroke(width), BannerColors.ShadowColor, Matrix3x2F64.Identity);
        }

        for (var i = 0; i < BannerShape.Bands.Length; i++)
        {
            var (from, to) = shape.FindBand(i);
            frame.Stroke(shape.CreateLine((from + to) / 2), new Stroke(to - from), shape.CreateBandColors(i), Matrix3x2F64.Identity);
        }

        Logo.Draw(frame, new PointF64(shape.LogoCenter.X - (shape.LogoSize / 2), shape.LogoCenter.Y - (shape.LogoSize / 2)), shape.LogoSize, Matrix3x2F64.Identity);
        Write(Logo.Name, 0, shape.Name, shape.NameSize, BannerColors.Light.Ink);
        Write(Logo.Suffix, Logo.NameLength, shape.Name, shape.NameSize, BannerColors.Light.Ink);
        Write(Logo.Tagline, 0, shape.Tagline, shape.TaglineSize, BannerColors.Light.Tagline);

        using (frame.Layer(new LayerOptions { Blur = 28, Opacity = .34 }))
        {
            frame.FillRoundedRect(new RoundedRectF64(place, Radius), BannerColors.ShadowColor);
        }

        using (frame.Clip(new RoundedRectF64(place, Radius)))
        {
            frame.DrawImage(app, place);
        }

        return frame.ToBitmap(s_size, new RenderOptions());

        void Write(GeometryPath path, double start, PointF64 at, double size, Color color)
            => frame.Fill(path, color, Matrix3x2F64.CreateScale(size / 100, size / 100) * Matrix3x2F64.CreateTranslation(at.X + (start * size / 100), at.Y));
    }

    private static Bitmap DrawApp(double scale)
    {
        var shot = ShotList.All.First(static shot => shot.Name == "hero-files");
        using var app = shot.Open(shot.Looks[1]);
        return shot.Capture(app, new CaptureOptions { Scale = scale, ShowSecrets = true });
    }
}
