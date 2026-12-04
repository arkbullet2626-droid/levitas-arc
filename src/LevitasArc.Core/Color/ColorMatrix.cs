namespace LevitasArc.Core.Color;

/// <summary>
/// A 5x5 colour matrix in the layout the Windows Magnification API expects.
/// Colours are row vectors [r, g, b, a, 1], so output = input * matrix.
/// Row 4 holds the offsets that are added to each channel.
/// </summary>
public sealed class ColorMatrix
{
    // Rec. 709 luminance weights, used for saturation.
    private const float Lr = 0.2126f, Lg = 0.7152f, Lb = 0.0722f;

    private readonly float[,] _m = new float[5, 5];

    public float this[int row, int col]
    {
        get => _m[row, col];
        set => _m[row, col] = value;
    }

    public static ColorMatrix Identity()
    {
        var m = new ColorMatrix();
        for (int i = 0; i < 5; i++) m[i, i] = 1f;
        return m;
    }

    /// <summary>Saturation: 0 = greyscale, 1 = unchanged, 2 = double.</summary>
    public static ColorMatrix Saturation(float s)
    {
        var m = Identity();
        float[] l = { Lr, Lg, Lb };
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                m[i, j] = (1f - s) * l[i] + (i == j ? s : 0f);
        return m;
    }

    /// <summary>Brightness: an offset from -1 to 1 added to each channel. 0 = unchanged.</summary>
    public static ColorMatrix Brightness(float offset)
    {
        var m = Identity();
        m[4, 0] = m[4, 1] = m[4, 2] = offset;
        return m;
    }

    /// <summary>Contrast around mid grey: 1 = unchanged, 0 = flat grey.</summary>
    public static ColorMatrix Contrast(float c)
    {
        var m = Identity();
        float offset = 0.5f * (1f - c);
        for (int i = 0; i < 3; i++)
        {
            m[i, i] = c;
            m[4, i] = offset;
        }
        return m;
    }

    /// <summary>Warmth from -1 (cool) to 1 (warm). 0 = unchanged.</summary>
    public static ColorMatrix Warmth(float w)
    {
        var m = Identity();
        w = Math.Clamp(w, -1f, 1f);
        m[0, 0] = 1f + 0.15f * w;  // red
        m[2, 2] = 1f - 0.15f * w;  // blue
        return m;
    }

    public static ColorMatrix operator *(ColorMatrix a, ColorMatrix b)
    {
        var r = new ColorMatrix();
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 5; j++)
            {
                float sum = 0f;
                for (int k = 0; k < 5; k++) sum += a[i, k] * b[k, j];
                r[i, j] = sum;
            }
        return r;
    }

    /// <summary>Applies the matrix to one colour (channels 0..1). Used by tests and previews.</summary>
    public (float R, float G, float B) Apply(float r, float g, float b)
    {
        float[] v = { r, g, b, 1f, 1f };
        float[] o = new float[3];
        for (int j = 0; j < 3; j++)
        {
            float sum = 0f;
            for (int k = 0; k < 5; k++) sum += v[k] * _m[k, j];
            o[j] = sum;
        }
        return (o[0], o[1], o[2]);
    }

    public bool IsIdentity(float tolerance = 1e-5f)
    {
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 5; j++)
                if (Math.Abs(_m[i, j] - (i == j ? 1f : 0f)) > tolerance) return false;
        return true;
    }

    /// <summary>Row-major copy, the layout MAGCOLOREFFECT uses.</summary>
    public float[] ToRowMajor()
    {
        var a = new float[25];
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 5; j++)
                a[i * 5 + j] = _m[i, j];
        return a;
    }
}
