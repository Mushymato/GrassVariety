using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace GrassVariety;

public sealed class ModConfig
{
    public int DefaultGrassWeight { get; set; } = 0;
    public Dictionary<string, int> OverrideGrassWeight { get; set; } = [];

    private Integration.IGenericModConfigMenuApi? gmcm;
    private IManifest mod = null!;
    private IModHelper help = null!;

    /// <summary>Add mod config to GMCM if available</summary>
    /// <param name="helper"></param>
    /// <param name="mod"></param>
    public void Register(IManifest mod, IModHelper help)
    {
        gmcm ??= help.ModRegistry.GetApi<Integration.IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        this.mod = mod;
        this.help = help;
        if (gmcm == null)
        {
            help.WriteConfig(this);
            return;
        }
        SetupMenu();
        return;
    }

    private void Reset()
    {
        DefaultGrassWeight = 0;
        OverrideGrassWeight.Clear();
    }

    public void ReloadMenu()
    {
        if (gmcm == null)
            return;
        gmcm.Unregister(mod);
        SetupMenu();
    }

    public void SetupMenu()
    {
        if (!Context.IsMainPlayer)
            return;
        if (gmcm == null)
            return;
        gmcm.Register(
            mod: mod,
            reset: () =>
            {
                Reset();
                help.WriteConfig(this);
            },
            save: () =>
            {
                help.WriteConfig(this);
                AssetManager.ApplyConfigWeights();
                GrassManager.Reactivate();
            },
            titleScreenOnly: false
        );
        foreach ((string key, GrassVarietyData data) in AssetManager.RawGrassVarieties)
        {
            if (string.IsNullOrEmpty(data.Texture) && Game1.content.DoesAssetExist<Texture2D>(data.Texture))
                continue;
            if (data.ByLocationAllowanceOnly)
                continue;
            if (!data.UserConfigurableWeights)
                continue;
            gmcm.AddComplexOption(
                mod,
                name: () => string.Empty,
                tooltip: () => key,
                draw: new GrassPreview(data, key == AssetManager.DEFAULT).Draw
            );
            gmcm.AddNumberOption(
                mod,
                () =>
                {
                    if (OverrideGrassWeight.TryGetValue(key, out int weight))
                        return weight;
                    return data.CurrentWeight;
                },
                value =>
                {
                    if (value >= 0)
                        OverrideGrassWeight[key] = value;
                    else
                        OverrideGrassWeight.Remove(key);
                },
                () => string.Empty,
                null,
                0,
                64
            );
        }
    }
}

internal class GrassPreview(GrassVarietyData data, bool isDefault)
{
    private readonly Texture2D grassTx = Game1.content.Load<Texture2D>(data.Texture);
    private readonly HashSet<byte> applyTo = isDefault
        ? [Grass.springGrass, Grass.blueGrass]
        : data.ApplyTo ?? [Grass.springGrass];
    private readonly HashSet<int> subVariants = (data.SubVariants ?? [0, 1, 2]).ToHashSet();

    internal void Draw(SpriteBatch b, Vector2 pos)
    {
        int xOffset = -GrassComp.SPRITE_WIDTH * 2 - 5;
        int yOffset = 4;
        foreach (byte applyTo in applyTo)
        {
            int yPos = GrassComp.ApplyToYIndex(applyTo).First();
            foreach (int subV in subVariants)
            {
                Rectangle sourceRect = new(
                    subV * GrassComp.SPRITE_WIDTH,
                    yPos * GrassComp.SPRITE_HEIGHT,
                    GrassComp.SPRITE_WIDTH,
                    GrassComp.SPRITE_HEIGHT
                );
                b.Draw(
                    grassTx,
                    new(pos.X + xOffset, pos.Y + yOffset),
                    sourceRect,
                    Color.White,
                    0,
                    Vector2.Zero,
                    2f,
                    SpriteEffects.None,
                    1f
                );
                xOffset -= GrassComp.SPRITE_WIDTH;
                yOffset = -yOffset;
            }
        }
    }
}
