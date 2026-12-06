using System.Collections.Generic;
using System.Linq;
using DualWield.Extensions;
using DualWield.Storage;
using UnityEngine;
using Verse;

namespace DualWield;

public class PawnRenderNodeWorker_DualWield : PawnRenderNodeWorker
{
    public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
    {
        return base.CanDrawNow(node, parms) && !parms.Portrait && !parms.pawn.Dead &&
               parms.pawn.Spawned && parms.pawn.Drafted;
    }

    public override void AppendDrawRequests(PawnRenderNode node, PawnDrawParms parms,
        List<PawnGraphicDrawRequest> requests)
    {
        requests.Add(new PawnGraphicDrawRequest(node));
    }

    public override void PostDraw(PawnRenderNode node, PawnDrawParms parms, Mesh mesh, Matrix4x4 matrix)
    {
        if (!Flags.DrawExtraWeaponsOnBack)
            return;

        var component = DualWieldUtility.Component;
        if (component == null || parms.pawn?.equipment == null)
            return;

        var state = component.GetOrCreatePawnState(parms.pawn);
        state.RefreshFromPawn(parms.pawn);
        var backWeapons = state.armSlots.Skip(2)
            .Where(x => x.isNonSecondaryFilled && x.reservationType == ReservationType.None && x.BoundWeapon != null)
            .Select(x => x.BoundWeapon)
            .ToList();
        if (backWeapons.Count == 0)
            return;

        var bodyScale = parms.pawn.story?.bodyType?.bodyGraphicScale ?? Vector2.one;
        var spacing = (bodyScale.x + bodyScale.y) / 8f;
        for (var i = 0; i < backWeapons.Count; i++)
        {
            var position = backWeapons.Count == 1 ? 0.5f : i / (float)(backWeapons.Count - 1);
            var horizontalOffset = Mathf.Lerp(-spacing, spacing, position);
            var drawPos = matrix.GetPosition() + new Vector3(horizontalOffset, 0f, 0f);
            PawnRenderUtility.DrawEquipmentAiming(backWeapons[i], drawPos, 180f);
        }
    }
}