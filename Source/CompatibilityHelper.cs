using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace DualWield;

[StaticConstructorOnStartup]
public static class CompatibilityHelper
{
    public static bool RunAndGunInstalled = ModLister.AnyModActiveNoSuffix(["MemeGoddess.RunAndGun"]);
    internal static Type CompRunAndGun;
    internal static PropertyInfo CompRunAndGunIsEnabled;
    
    static CompatibilityHelper()
    {
        if (!RunAndGunInstalled)
            return;

        CompRunAndGun = AccessTools.TypeByName("RunAndGun.CompRunAndGun");
        if (CompRunAndGun == null)
        {
            Log.Error("Unable to set up RunAndGun compat, Comp type returned null");
            return;
        }
        
        CompRunAndGunIsEnabled = AccessTools.Property(CompRunAndGun, "isEnabled");
        if (CompRunAndGunIsEnabled == null) 
            Log.Error("Unable to set up RunAndGun compat, property IsEnabled returned null");
    }
}
