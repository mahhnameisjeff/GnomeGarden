using Godot;

namespace GnomeGarden;

/// <summary>Gives a model from a file the drawn look of the garden. Its own colors and pictures stay.</summary>
public static class Toon
{
    /// <summary>A picture so small is a list of plain colors, or made of large dots. Smoothing would mix them.</summary>
    private const int SmallPicture = 64;

    private static readonly Shader Look = GD.Load<Shader>("res://look/toon.gdshader");

    public static void Paint(Node model, Figure figure)
    {
        var painted = new Dictionary<Material, ShaderMaterial>();
        var plain = new StandardMaterial3D();
        foreach (var part in model.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().Where(p => p.Mesh is not null))
        {
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++)
            {
                // Glass stays glass.
                if ((part.GetActiveMaterial(i) ?? plain) is not BaseMaterial3D old || (old.Transparency != BaseMaterial3D.TransparencyEnum.Disabled && old.AlbedoColor.A < 0.5f))
                {
                    continue;
                }

                if (!painted.TryGetValue(old, out var paint))
                {
                    paint = Copy(old, figure);
                    painted.Add(old, paint);
                }

                part.SetSurfaceOverrideMaterial(i, paint);
            }
        }
    }

    private static ShaderMaterial Copy(BaseMaterial3D old, Figure figure)
    {
        var paint = new ShaderMaterial { Shader = Look };
        var picture = figure.Pictures.TryGetValue(old.ResourceName, out var other) ? other : old.AlbedoTexture;
        paint.SetShaderParameter("color", old.AlbedoColor);
        paint.SetShaderParameter("lift", figure.Lift);
        paint.SetShaderParameter(picture?.GetWidth() > SmallPicture ? "fine_picture" : "picture", picture!);
        paint.SetShaderParameter("tiles", new Vector4(old.Uv1Scale.X, old.Uv1Scale.Y, old.Uv1Offset.X, old.Uv1Offset.Y));
        paint.SetShaderParameter("uses_second_layout", figure.SecondLayout.Contains(old.ResourceName));
        paint.SetShaderParameter("uses_vertex_colors", old.VertexColorUseAsAlbedo);
        paint.SetShaderParameter("stays_whole", true);
        paint.SetShaderParameter("solid_from", old.Transparency switch
        {
            BaseMaterial3D.TransparencyEnum.Disabled => 0,
            BaseMaterial3D.TransparencyEnum.AlphaScissor => old.AlphaScissorThreshold,
            _ => 0.5f,
        });
        return paint;
    }
}
