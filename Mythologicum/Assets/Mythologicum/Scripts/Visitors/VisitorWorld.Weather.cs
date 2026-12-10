namespace Mythologicum
{
    public sealed partial class VisitorWorld
    {
        private ParkWeather weather;
        public void ConfigureWeather(ParkWeather value) => weather = value;
    }
}
