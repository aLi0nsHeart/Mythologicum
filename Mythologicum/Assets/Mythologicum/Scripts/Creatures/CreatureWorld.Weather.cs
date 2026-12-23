namespace Mythologicum
{
    public sealed partial class CreatureWorld
    {
        private ParkWeather weather;
        public void ConfigureWeather(ParkWeather value) => weather = value;
    }
}
