using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GVX.Rendering;

namespace GVX.Tests.Rendering;

// UiRenderer le dice a la GPU cómo leer los vértices con estas constantes, e ImGui los entrega con esta misma
// disposición (el editor lo comprueba al arrancar). Si no coincidieran, la interfaz saldría corrupta.
public class UiVertexTests
{
    [Fact]
    public void SizeInBytes_MatchesRealSize()
    {
        Assert.Equal(20, UiVertex.SizeInBytes);
        Assert.Equal(UiVertex.SizeInBytes, Unsafe.SizeOf<UiVertex>());
        Assert.Equal(UiVertex.SizeInBytes, Marshal.SizeOf<UiVertex>());
    }

    [Fact]
    public void Offsets_MatchRealLayout()
    {
        Assert.Equal(UiVertex.PositionOffset, (int)Marshal.OffsetOf<UiVertex>(nameof(UiVertex.Position)));
        Assert.Equal(UiVertex.TexCoordOffset, (int)Marshal.OffsetOf<UiVertex>(nameof(UiVertex.TexCoord)));
        Assert.Equal(UiVertex.ColorOffset, (int)Marshal.OffsetOf<UiVertex>(nameof(UiVertex.Color)));
    }
}
