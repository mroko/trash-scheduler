using Android.Graphics;
using Color = Android.Graphics.Color;
using Paint = Android.Graphics.Paint;

namespace TrashScheduler.Mobile;

/// <summary>A square picture with one vertical stripe per waste type, as in the calendar.</summary>
public static class ColourStripes
{
    private const int Size = 192;
    private const int Line = 4;

    public static Bitmap Draw(IReadOnlyList<string> colours)
    {
        var bitmap = Bitmap.CreateBitmap(Size, Size, Bitmap.Config.Argb8888!)!;
        using var canvas = new Canvas(bitmap);
        using var paint = new Paint();

        // Grey lines keep black, white and repeated colours visible on any background
        canvas.DrawColor(Color.Gray);
        for (var i = 0; i < colours.Count; i++)
        {
            paint.Color = Color.ParseColor(colours[i]);
            canvas.DrawRect(Edge(i) + Line, Line, Edge(i + 1), Size - Line, paint);
        }

        return bitmap;

        int Edge(int stripe) => stripe * (Size - Line) / colours.Count;
    }
}
