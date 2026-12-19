// A hand-made rig animation that isn't in the Sprite rig lab
namespace Lightrealm.Rig
{
    public static partial class RigData
    {
        static RigData()
        {
            // a shield's strap is held behind it
            if (Weapons.TryGetValue("shield", out var sh))
            {
                Weapons["shield"] = new WeaponArt(sh.Two, true, sh.Px);
            }

            Anims["walk"] = new Anim(0.62f, true, new float[] { 0.7f, 0.8f, 0.8f, 0.7f }, null, new[]
            {
                Key.Rest,
                // front leg reaches forward, back leg pushes off, a little lean and lift
                Key.Of(new float[] { 1f, -1.5f, 3f, -1f, -26f, 20f, 1f, 12f, 72f, 5f, 12f, 0f, 0f }),
                // legs pass under the hips (the low point of the step)
                Key.Of(new float[] { 1f, 0.5f, 2f, 0f, -3f, 3f, 2f, 12.5f, 70f, 0f, 13f, 0f, 0f }),
                // the other step: back leg comes through, the free hand swings back
                Key.Of(new float[] { 1f, -1.5f, 3f, -1f, 18f, -24f, 3f, 11.5f, 68f, -4f, 13.5f, 0f, 0f }),
                Key.Rest,
            });
        }
    }
}
