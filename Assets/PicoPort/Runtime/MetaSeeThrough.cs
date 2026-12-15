// PICO port of QuestSaber's MetaSeeThrough: same API, PICO video seethrough underneath
// (Assets/Scripts/PICO/PicoSeeThrough.cs initializes itself and keeps the guardian off).
namespace QuestSaber
{
    public static class MetaSeeThrough
    {
        public static bool Enabled => PICO.PicoSeeThrough.Enabled;

        public static void SetEnabled(bool enabled) => PICO.PicoSeeThrough.SetEnabled(enabled);
    }
}
