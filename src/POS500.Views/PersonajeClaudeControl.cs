using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using POS500.Common;

namespace POS500.Views;

/// <summary>
/// Personaje pixel-art de Claude ("Chispa") dibujado por código. Replica el
/// diseño de docs/personaje/claude.html (fuente de verdad del arte). Expone una
/// DP <see cref="Estado"/> con los ánimos; cada uno tiene su animación.
///
/// Es solo-presentación: no toca datos ni lógica. Se puede cambiar el arte sin
/// afectar nada más.
/// </summary>
public class PersonajeClaudeControl : FrameworkElement
{
    // Paleta (igual que claude.html / PERSONAJE.md)
    private static readonly Brush Crema = Congelar("#F6EEDF");
    private static readonly Brush Sombra = Congelar("#E7D7BD");
    private static readonly Brush Contorno = Congelar("#5A4632");
    private static readonly Brush Ojo = Congelar("#3A2E28");
    private static readonly Brush OjoTriste = Congelar("#415A72");
    private static readonly Brush BocaPincel = Congelar("#8A5A3C");
    private static readonly Brush Chispa = Congelar("#F4B740");
    private static readonly Brush Azul = Congelar("#6E8CA8");
    private static readonly Brush Mejilla = Congelar(Color.FromArgb(140, 224, 138, 110));

    private readonly DispatcherTimer _reloj;
    private double _t;          // segundos
    private readonly Random _rnd = new();

    public PersonajeClaudeControl()
    {
        _reloj = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _reloj.Tick += (_, _) => { _t += 0.05; InvalidateVisual(); };
        Loaded += (_, _) => _reloj.Start();
        Unloaded += (_, _) => _reloj.Stop();
    }

    public static readonly DependencyProperty EstadoProperty = DependencyProperty.Register(
        nameof(Estado), typeof(EstadoPersonaje), typeof(PersonajeClaudeControl),
        new FrameworkPropertyMetadata(EstadoPersonaje.Quieto, FrameworkPropertyMetadataOptions.AffectsRender));

    public EstadoPersonaje Estado
    {
        get => (EstadoPersonaje)GetValue(EstadoProperty);
        set => SetValue(EstadoProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        double s = Math.Min(w, h) / 48.0;
        double ox = (w - 48 * s) / 2, oy = (h - 48 * s) / 2;
        dc.PushTransform(new TranslateTransform(ox, oy));
        dc.PushTransform(new ScaleTransform(s, s));

        // --- parámetros por estado ---
        // sonrisa: >0 sonríe, 0 boca NEUTRA (reposo), <0 boca triste.
        double bob = Math.Sin(_t * 2.3) * 1.4;
        Brush cuerpo = Crema, borde = Contorno;
        double chispaPulso = 1, sonrisa = 0, bocaAbierta = 0, inclina = 0, ojoEscala = 1;
        bool triste = false, destellos = false, bocaRedonda = false;
        bool parpadea = ((int)(_t * 1000) % 2600) < 90;   // parpadeo ocasional
        string glow = "#CC785C"; double glowA = 0.30;

        switch (Estado)
        {
            case EstadoPersonaje.Pensando:
                bob = Math.Sin(_t * 1.6) * 1.0;
                chispaPulso = 1 + Math.Sin(_t * 6) * 0.4; sonrisa = 0.4; glowA = 0.30;
                break;
            case EstadoPersonaje.Hablando:
                bocaAbierta = Math.Sin(_t * 9) > 0 ? 1 : 0;
                break;
            case EstadoPersonaje.Feliz:
                bob = -Math.Abs(Math.Sin(_t * 4)) * 5; sonrisa = 1.4; destellos = true;
                glow = "#CC785C"; glowA = 0.5; chispaPulso = 1.2;
                break;
            case EstadoPersonaje.Asombrado:
                // ojos grandes, boca en "o", pequeño respingo hacia arriba
                bob = -2 - Math.Abs(Math.Sin(_t * 3)) * 1.2; ojoEscala = 1.45; bocaRedonda = true;
                chispaPulso = 1 + Math.Sin(_t * 9) * 0.5; glow = "#F4B740"; glowA = 0.45;
                parpadea = false; // los ojos quedan bien abiertos
                break;
            case EstadoPersonaje.Riendo:
                // rebote alegre con sonrisa grande y un leve temblorcito
                bob = -Math.Abs(Math.Sin(_t * 7)) * 4 + Math.Sin(_t * 22) * 0.4;
                sonrisa = 1.7; destellos = true; glow = "#CC785C"; glowA = 0.5; chispaPulso = 1.25;
                break;
            case EstadoPersonaje.Preocupado:
                borde = Azul; inclina = 6; sonrisa = -1; triste = true;
                glow = "#6E8CA8"; glowA = 0.30; bob = Math.Sin(_t * 1.2) * 0.8;
                break;
            case EstadoPersonaje.Triste:
                // más marcado que Preocupado: cuando se acaban los tokens
                borde = Azul; inclina = 8; sonrisa = -1.4; triste = true;
                glow = "#6E8CA8"; glowA = 0.35; bob = Math.Sin(_t * 0.9) * 0.6;
                chispaPulso = 0.7; ojoEscala = 0.9;
                break;
        }

        // glow de fondo
        var radial = new RadialGradientBrush(
            Color.FromArgb((byte)(glowA * 255), ColorDe(glow).R, ColorDe(glow).G, ColorDe(glow).B),
            Color.FromArgb(0, 0, 0, 0))
        { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.55, RadiusY = 0.55 };
        radial.Freeze();
        dc.DrawEllipse(radial, null, new Point(24, 24), 24, 24);

        // inclinación (preocupado)
        if (inclina != 0)
            dc.PushTransform(new RotateTransform(inclina, 24, 24));

        double y = bob;

        // chispa / antena
        var cPincel = Estado == EstadoPersonaje.Preocupado ? Opaco(Chispa, 0.25) : Chispa;
        double sx = 24, sy = 6 + y, sp = chispaPulso;
        dc.DrawRectangle(cPincel, null, new Rect(sx - 0.5, sy - 2 * sp, 1, 4 * sp));
        dc.DrawRectangle(cPincel, null, new Rect(sx - 2 * sp, sy - 0.5, 4 * sp, 1));
        // tallo
        dc.DrawRectangle(borde, null, new Rect(23.5, 9 + y, 1, 2));

        // cuerpo (ghost)
        dc.DrawGeometry(cuerpo, new Pen(borde, 1) { LineJoin = PenLineJoin.Round }, CuerpoGeometria(y));
        dc.DrawRectangle(Opaco(Sombra, 0.5), null, new Rect(13, 30 + y, 22, 3));

        // mejillas
        dc.DrawEllipse(Mejilla, null, new Point(15.5, 26 + y), 2, 1.6);
        dc.DrawEllipse(Mejilla, null, new Point(32.5, 26 + y), 2, 1.6);

        // ojos
        var ojo = triste ? OjoTriste : Ojo;
        double ey = 22 + y;
        if (parpadea)
        {
            dc.DrawRectangle(ojo, null, new Rect(17.3, ey, 3.4, 0.9));
            dc.DrawRectangle(ojo, null, new Rect(27.3, ey, 3.4, 0.9));
        }
        else
        {
            double r = 2.1 * ojoEscala;
            dc.DrawEllipse(ojo, null, new Point(19, ey), r, r);
            dc.DrawEllipse(ojo, null, new Point(29, ey), r, r);
            dc.DrawRectangle(Crema, null, new Rect(18.1, ey - 1.1, 0.9, 0.9));
            dc.DrawRectangle(Crema, null, new Rect(28.1, ey - 1.1, 0.9, 0.9));
        }

        // boca
        double my = 28 + y;
        if (bocaRedonda)
            // "o" de asombro
            dc.DrawEllipse(null, new Pen(BocaPincel, 0.9), new Point(24, my + 0.6), 1.5, 1.8);
        else if (bocaAbierta > 0)
            dc.DrawEllipse(BocaPincel, null, new Point(24, my + 0.5), 2.2, 2.4);
        else
            dc.DrawGeometry(null, new Pen(BocaPincel, 0.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                BocaGeometria(my, sonrisa));

        if (inclina != 0) dc.Pop();

        // destellos (feliz)
        if (destellos)
        {
            var pts = new[] { (8.0, 14.0), (40, 16), (10, 34), (39, 33), (24, 2) };
            for (int i = 0; i < pts.Length; i++)
                if (((int)(_t * 5) + i) % 2 == 0)
                    dc.DrawRectangle(Chispa, null, new Rect(pts[i].Item1, pts[i].Item2 + y, 1.4, 1.4));
        }

        dc.Pop(); // scale
        dc.Pop(); // translate
    }

    private static Geometry CuerpoGeometria(double y)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(11, 24 + y), true, true);
            c.ArcTo(new Point(37, 24 + y), new Size(13, 13), 0, true, SweepDirection.Clockwise, true, true);
            c.LineTo(new Point(37, 33 + y), true, true);
            c.ArcTo(new Point(29, 33 + y), new Size(4, 4), 0, false, SweepDirection.Counterclockwise, true, true);
            c.ArcTo(new Point(19, 33 + y), new Size(5, 4), 0, false, SweepDirection.Counterclockwise, true, true);
            c.ArcTo(new Point(11, 33 + y), new Size(4, 4), 0, false, SweepDirection.Counterclockwise, true, true);
        }
        g.Freeze();
        return g;
    }

    private static Geometry BocaGeometria(double my, double sonrisa)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            if (Math.Abs(sonrisa) < 0.25)
            {
                // boca NEUTRA (inexpresiva 😐): una rayita recta
                c.BeginFigure(new Point(21.6, my + 0.4), false, false);
                c.LineTo(new Point(26.4, my + 0.4), true, true);
            }
            else if (sonrisa > 0)
            {
                c.BeginFigure(new Point(21.3, my - 0.5), false, false);
                c.ArcTo(new Point(26.7, my - 0.5), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, true);
            }
            else
            {
                c.BeginFigure(new Point(21.8, my + 1.5), false, false);
                c.ArcTo(new Point(26.2, my + 1.5), new Size(2.4, 2.4), 0, false, SweepDirection.Counterclockwise, true, true);
            }
        }
        g.Freeze();
        return g;
    }

    private static Brush Congelar(string hex)
    {
        var b = new SolidColorBrush(ColorDe(hex)); b.Freeze(); return b;
    }
    private static Brush Congelar(Color col)
    {
        var b = new SolidColorBrush(col); b.Freeze(); return b;
    }
    private static Brush Opaco(Brush origen, double alpha)
    {
        var c = ((SolidColorBrush)origen).Color;
        var b = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B));
        b.Freeze(); return b;
    }
    private static Color ColorDe(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
