using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public sealed partial class ParkManagementPresentation
    {
        private GameObject safetyRoot;
        private Text safetyStatus,safetyPopulation;
        public Button AlarmButton {get;private set;}
        public void OpenSafety(){view.Open();ShowPage(5);}
        private void BuildSafetyReport()
        {
            safetyRoot=ManagementWidgets.Rect(view.Content,"Park safety report",Vector2.zero,new Vector2(630,800)).gameObject;
            view.SectionHeading(safetyRoot.transform,"Emergency procedures",new Rect(12,86,606,46),"security.ui.emergency");
            var explanation=view.Label(safetyRoot.transform,"Alarm explanation",new Rect(28,148,574,140),view.Definition.smallSize);
            Loc.Set(explanation,"security.ui.alarm_description");
            safetyStatus=view.Label(safetyRoot.transform,"Alarm status",new Rect(28,310,574,70));safetyStatus.alignment=TextAnchor.MiddleCenter;
            AlarmButton=view.ActionButton(safetyRoot.transform,"Toggle park alarm",new Rect(100,402,430,54),()=>{visitors.SetParkAlarm(!visitors.AlarmActive);Refresh();});
            view.SectionHeading(safetyRoot.transform,"Emergency occupancy heading",new Rect(12,492,606,46),"security.ui.shelter");
            safetyPopulation=view.Label(safetyRoot.transform,"Emergency occupancy",new Rect(28,554,574,160),view.Definition.smallSize);
            safetyPopulation.alignment=TextAnchor.MiddleCenter;safetyRoot.SetActive(false);
        }
        private void RefreshSafetyReport()
        {
            RenderPage();
            safetyStatus.text=Loc.Text(visitors.AlarmActive?"security.ui.alarm_active":"security.ui.alarm_inactive");
            AlarmButton.interactable=visitors.AlarmActive||visitors.CanActivateAlarm;
            Loc.Set(AlarmButton.GetComponentInChildren<Text>(),visitors.AlarmActive?"security.ui.all_clear":"security.ui.activate_alarm");
            int open=0,capacity=0;
            foreach(var building in buildings.Records)if(building.IsOpen&&building.Footprint.Definition.kind==BuildingKind.Bunker)
            {open++;capacity+=building.Footprint.Definition.bunkerCapacity;}
            safetyPopulation.text=Loc.Format("security.ui.shelter_counts",visitors.ShelteredVisitors,capacity,open)
                +(visitors.CanActivateAlarm?"":"\n\n"+Loc.Text("security.ui.research_bunkers"));
            safetyStatus.font=LocalizationFonts.For(view.Definition.font,safetyStatus.text);
            safetyPopulation.font=LocalizationFonts.For(view.Definition.font,safetyPopulation.text);
        }
    }
}
