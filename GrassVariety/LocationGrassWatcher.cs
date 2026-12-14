using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Delegates;
using StardewValley.Extensions;
using StardewValley.TerrainFeatures;

namespace GrassVariety;

internal sealed class LocationGrassWatcher(GameLocation location) : IDisposable
{
    internal const string LocationData_AllowedVarietyPrefix = $"{ModEntry.ModId}_AllowedVarietyPrefix";

    private bool IsActive = false;
    private List<GrassVarietyData>[] grassVarietiesForLocation = AssetManager.InitGrassVarieties();
    private readonly Dictionary<Grass, int> grassAdditionalSourceOffset = [];

    internal static LocationGrassWatcher? Create(GameLocation location)
    {
        if (location == null || location.map == null)
        {
            return null;
        }
        return new LocationGrassWatcher(location);
    }

    private static bool TryGetLocationalProperty(
        GameLocation location,
        string propKey,
        [NotNullWhen(true)] out string? prop
    )
    {
        prop = null;
        if (location == null)
            return false;
        if (location.GetData()?.CustomFields?.TryGetValue(propKey, out prop) ?? false)
        {
            return !string.IsNullOrWhiteSpace(prop);
        }
        if (location.Map != null && location.Map.Properties != null && location.TryGetMapProperty(propKey, out prop))
        {
            return !string.IsNullOrWhiteSpace(prop);
        }
        if (location.GetLocationContext()?.CustomFields?.TryGetValue(propKey, out prop) ?? false)
        {
            return !string.IsNullOrWhiteSpace(prop);
        }
        return false;
    }

    internal void Activate(bool forceNewPlacement = false)
    {
        if (IsActive || grassVarietiesForLocation is null)
            return;
        if (!TryGetLocationalProperty(location, LocationData_AllowedVarietyPrefix, out string? allowedVarietyPrefix))
        {
            allowedVarietyPrefix = null;
        }
        if (allowedVarietyPrefix != null)
        {
            ModEntry.Log($"Grass allowed variety prefix for {location.NameOrUniqueName}: '{allowedVarietyPrefix}'");
        }

        byte grassType = 1;
        GameStateQueryContext ctx = new(location, Game1.player, null, null, null);
        foreach (List<GrassVarietyData> varieties in AssetManager.GrassVarieties)
        {
            int grassVarietyCount = 0;
            List<GrassVarietyData> grassList = grassVarietiesForLocation[grassType - 1];
            grassList.Clear();
            foreach (GrassVarietyData variety in varieties)
            {
                if (allowedVarietyPrefix == null)
                {
                    if (variety.ByLocationAllowanceOnly)
                        continue;
                }
                else
                {
                    if (!variety.Id.StartsWith(allowedVarietyPrefix))
                        continue;
                }

                if (GameStateQuery.CheckConditions(variety.Condition, ctx))
                {
                    grassVarietyCount++;
                    for (int i = 0; i < variety.CurrentWeight; i++)
                    {
                        grassList.Add(variety);
                    }
                }
            }
            if (grassVarietyCount > 0)
                ModEntry.LogOnce(
                    $"{grassVarietyCount} varieties for grass type {grassType} in {location.NameOrUniqueName}"
                );
            grassType++;
        }

        foreach (TerrainFeature feature in location.terrainFeatures.Values)
        {
            if (feature is not Grass grass)
                continue;
            GrassManager.ChooseAndApplyGrassVariety(grassVarietiesForLocation, grass, newPlacement: forceNewPlacement);
        }

        location.terrainFeatures.OnValueAdded += OnNewGrassAdded;
        location.terrainFeatures.OnValueRemoved += OnGrassRemoved;
        location.terrainFeatures.OnValueTargetUpdated += OnGrassChanged;
        IsActive = true;
    }

    internal void Deactivate()
    {
        if (!IsActive)
            return;
        grassAdditionalSourceOffset.Clear();
        location.terrainFeatures.OnValueAdded -= OnNewGrassAdded;
        location.terrainFeatures.OnValueRemoved -= OnGrassRemoved;
        location.terrainFeatures.OnValueTargetUpdated -= OnGrassChanged;
        IsActive = false;
    }

    private void OnNewGrassAdded(Vector2 key, TerrainFeature value)
    {
        if (value is Grass grass)
            GrassManager.ChooseAndApplyGrassVariety(grassVarietiesForLocation, grass, newPlacement: true);
    }

    private void OnGrassRemoved(Vector2 key, TerrainFeature value)
    {
        if (value is Grass grass)
            grassAdditionalSourceOffset.Remove(grass);
    }

    private void OnGrassChanged(Vector2 key, TerrainFeature old_target_value, TerrainFeature new_target_value)
    {
        OnGrassRemoved(key, old_target_value);
        OnNewGrassAdded(key, new_target_value);
    }

    public void Dispose()
    {
        if (grassVarietiesForLocation == null)
            return;
        Deactivate();
        grassVarietiesForLocation = null!;
        GC.SuppressFinalize(this);
    }

    internal void SetGrassSourceOffset()
    {
        grassAdditionalSourceOffset.RemoveWhere(kv => kv.Key.Location == null);
        foreach ((Grass grass, int yOffset) in grassAdditionalSourceOffset)
        {
            grass.grassSourceOffset.Value += yOffset * GrassComp.Y_HEIGHT;
        }
    }

    internal void UnsetGrassSourceOffset()
    {
        foreach ((Grass grass, int yOffset) in grassAdditionalSourceOffset)
        {
            grass.grassSourceOffset.Value -= yOffset * GrassComp.Y_HEIGHT;
        }
    }

    internal void AddGrassSourceOffset(Grass instance, int yOffset)
    {
        grassAdditionalSourceOffset[instance] = yOffset;
    }

    internal void RemoveGrassSourceOffset(Grass instance)
    {
        grassAdditionalSourceOffset.Remove(instance);
    }

    ~LocationGrassWatcher() => Dispose();
}
