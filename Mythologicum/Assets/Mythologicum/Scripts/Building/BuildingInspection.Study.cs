using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public sealed partial class BuildingInspection
    {
        private bool studyPickerOpen;
        private int studyPage;
        private Text studyPageText,studyEmpty;
        private readonly List<CreatureDefinition> studyMatches=new List<CreatureDefinition>();
        private readonly List<Button> studyButtons=new List<Button>();
        public GameObject StudyPickerRoot {get;private set;}
        public InputField StudySearch {get;private set;}
        public Button ChooseStudyButton {get;private set;}
        public Button PreviousStudyPage {get;private set;}
        public Button NextStudyPage {get;private set;}
        public IReadOnlyList<Button> StudyPickerButtons=>studyButtons;
        private void CreateStudyPicker(Transform parent)
        {
            float width=frame.Definition.optionsRect.width;
            ChooseStudyButton=frame.ActionButton(studyRow.Root.transform,"Choose study species",new Rect(0,30,width,40),()=>{studyPickerOpen=true;studyPage=0;StudySearch.SetTextWithoutNotify("");Refresh();},22);
            var root=frame.Panel(parent,"Study species picker",frame.Definition.optionsRect,null,frame.Definition.teal);
            StudyPickerRoot=root.gameObject;
            var search=frame.Panel(root,"Search species",new Rect(8,8,width-136,36),null,frame.Definition.recess);
            var hit=search.gameObject.AddComponent<Image>();hit.color=Color.clear;UIThemeElement.Mark(hit.gameObject,UIThemeRole.Ignore);
            StudySearch=search.gameObject.AddComponent<InputField>();StudySearch.targetGraphic=hit;StudySearch.characterLimit=64;
            var area=ManagementWidgets.Rect(search,"Search text area",new Vector2(10,2),new Vector2(width-156,32));area.gameObject.AddComponent<RectMask2D>();
            StudySearch.textComponent=Label(area,"Species search text",Vector2.zero,area.sizeDelta,20);StudySearch.textComponent.resizeTextForBestFit=false;
            var placeholder=Label(area,"Species search placeholder",Vector2.zero,area.sizeDelta,20);Loc.Set(placeholder,"study.picker.search");placeholder.color=frame.Definition.gold;
            StudySearch.placeholder=placeholder;StudySearch.customCaretColor=true;StudySearch.caretColor=frame.Definition.text;StudySearch.caretWidth=2;
            StudySearch.onValueChanged.AddListener(_=>{studyPage=0;RefreshStudyPicker();});
            var back=frame.ActionButton(root,"Back to research centre",new Rect(width-120,8,112,36),()=>{studyPickerOpen=false;Refresh();},20);
            Loc.Set(back.GetComponentInChildren<Text>(),"amenity.ui.back");
            float cell=(width-32)/3;
            for(int i=0;i<9;i++)
            {
                int slot=i;var button=frame.ActionButton(root,"Study species choice "+i,new Rect(8+i%3*(cell+8),52+i/3*48,cell,40),()=>SelectStudySlot(slot),19);
                studyButtons.Add(button);
            }
            studyEmpty=Label(root,"No matching species",new Vector2(8,96),new Vector2(width-16,40),22);studyEmpty.alignment=TextAnchor.MiddleCenter;Loc.Set(studyEmpty,"study.picker.empty");
            PreviousStudyPage=frame.ActionButton(root,"Previous study species page",new Rect(8,204,32,40),()=>{studyPage--;RefreshStudyPicker();},22);PreviousStudyPage.GetComponentInChildren<Text>().text="<";
            NextStudyPage=frame.ActionButton(root,"Next study species page",new Rect(width-40,204,32,40),()=>{studyPage++;RefreshStudyPicker();},22);NextStudyPage.GetComponentInChildren<Text>().text=">";
            studyPageText=Label(root,"Study species page",new Vector2(48,204),new Vector2(width-96,40),20);studyPageText.alignment=TextAnchor.MiddleCenter;
            StudyPickerRoot.SetActive(false);
        }
        private void RefreshStudyPicker()
        {
            studyMatches.Clear();string query=StudySearch.text.Trim();
            foreach(var definition in species)if(definition!=null&&(query.Length==0||definition.DisplayName.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0))studyMatches.Add(definition);
            studyMatches.Sort((a,b)=> {
                int allowed = (staff.Progression?.AllowsSpeciesStudy(b.name) ?? true).CompareTo(staff.Progression?.AllowsSpeciesStudy(a.name) ?? true);
                return allowed != 0 ? allowed : string.Compare(a.DisplayName,b.DisplayName,StringComparison.CurrentCultureIgnoreCase);
            });
            int count=Math.Max(1,(studyMatches.Count+8)/9);studyPage=Mathf.Clamp(studyPage,0,count-1);
            for(int i=0;i<studyButtons.Count;i++)
            {
                int index=studyPage*9+i;var button=studyButtons[i];button.gameObject.SetActive(index<studyMatches.Count);
                if(index>=studyMatches.Count)continue;
                var label=button.GetComponentInChildren<Text>();label.text=studyMatches[index].DisplayName;label.font=LocalizationFonts.For(frame.Definition.font,label.text);
                button.interactable = staff.Progression?.AllowsSpeciesStudy(studyMatches[index].name) ?? true;
                (button as ArtDecoPatternButton)?.SetChosen(staff.ResearchTarget(selected)==studyMatches[index]);
            }
            studyEmpty.gameObject.SetActive(studyMatches.Count==0);studyPageText.text=Loc.Format("amenity.ui.page",studyPage+1,count);
            PreviousStudyPage.interactable=studyPage>0;NextStudyPage.interactable=studyPage+1<count;
        }
        private void SelectStudySlot(int slot)
        {
            int index=studyPage*9+slot;
            if(!ValidSelection||Kind!=BuildingKind.ResearchCentre||index>=studyMatches.Count)return;
            staff.SetResearchTarget(selected,studyMatches[index]);studyPickerOpen=false;Refresh();
        }
    }
}
