using UnityEngine;

namespace Nailers.Depression
{
    // The Depression level's extra HUD: everything else is drawn by RoomLevelDirector (RoomLevelPresentation.cs).
    public sealed partial class DepressionLevelDirector
    {
        // Marks on the statue's health bar where the next phase starts (2/3 and 1/3).
        protected override void DrawBossBarExtras()
        {
            Fill(new Rect(580 + 440 / 3f, 66, 2, 15), new Color(1, 1, 1, .5f));
            Fill(new Rect(580 + 880 / 3f, 66, 2, 15), new Color(1, 1, 1, .5f));
        }
    }
}
