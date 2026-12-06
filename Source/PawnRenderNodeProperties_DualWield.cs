using Verse;

namespace DualWield;

public class PawnRenderNodeProperties_DualWield : PawnRenderNodeProperties
{
    public PawnRenderNodeProperties_DualWield()
    {
        useGraphic = false;
        drawData = DrawData.NewWithData(new DrawData.RotationalData(Rot4.North, 90f));
    }
}