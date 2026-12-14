using System.Drawing.Drawing2D;

namespace Manette8Bits;

/// <summary>Affiche la position d'un stick : entrée (cercle gris) et valeur envoyée (point bleu).</summary>
sealed class StickView : Control
{
    short _inX, _inY, _outX, _outY;

    public StickView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(180, 180);
        BackColor = Color.White;
    }

    public void SetValues(short inX, short inY, short outX, short outY)
    {
        if (inX == _inX && inY == _inY && outX == _outX && outY == _outY) return;
        (_inX, _inY, _outX, _outY) = (inX, inY, outX, outY);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(Width, Height) - 12;
        var area = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);
        float cx = area.X + size / 2f, cy = area.Y + size / 2f;

        using var border = new Pen(Color.FromArgb(200, 200, 200));
        g.DrawRectangle(border, area);
        g.DrawEllipse(border, area);
        g.DrawLine(border, area.Left, cy, area.Right, cy);
        g.DrawLine(border, cx, area.Top, cx, area.Bottom);

        PointF ToScreen(short x, short y) =>
            new(cx + x / 32768f * size / 2f, cy - y / 32768f * size / 2f);

        var pIn = ToScreen(_inX, _inY);
        using (var pen = new Pen(Color.Gray, 2))
            g.DrawEllipse(pen, pIn.X - 8, pIn.Y - 8, 16, 16);

        var pOut = ToScreen(_outX, _outY);
        using (var brush = new SolidBrush(Color.FromArgb(0, 120, 215)))
            g.FillEllipse(brush, pOut.X - 5, pOut.Y - 5, 10, 10);
    }
}
