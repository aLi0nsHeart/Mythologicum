using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>A bounded, paged species roster; additional species never lengthen the location summary.</summary>
    public sealed class ExpeditionRegionPresentation
    {
        private readonly ExpeditionMapPresentation view;
        private readonly ExpeditionMapDefinition layout;
        private readonly Func<string,string> speciesName;
        private readonly List<string> species=new List<string>();
        private readonly Text rosterHeading, pageCaption, empty;
        private readonly Text[] names;
        private readonly Image[] icons;
        private readonly Button[] creatureLinks;
        private string regionId;
        private int signature, language=-1;
        public RectTransform Root {get;}
        public Text Heading {get;}
        public Text Permit {get;}
        public Text MissionStatus {get;}
        public Button Previous {get;}
        public Button Next {get;}
        public int Page {get;private set;}
        public int PageSize=>names.Length;
        public int PageCount=>Mathf.Max(1,(species.Count+PageSize-1)/PageSize);
        public IReadOnlyList<Text> CreatureLabels=>names;
        public IReadOnlyList<string> SpeciesIds=>species;
        public IReadOnlyList<Button> CreatureLinks=>creatureLinks;
        public ExpeditionRegionPresentation(ExpeditionMapPresentation view,Func<string,string> speciesName,Action<string> openCreature=null)
        {
            this.view=view;this.speciesName=speciesName;layout=view.Definition;
            Root=view.Panel(view.Window,"Selected region plaque",layout.regionRect,layout.bluePattern,layout.blue,3);
            Heading=view.Label(Root,"Region name",layout.regionHeadingRect,null,layout.headingSize,TextAnchor.MiddleCenter);
            Fit(Heading,layout.bodySize);
            Permit=view.Label(Root,"Selected expedition region",layout.regionPermitRect,null,layout.smallSize,TextAnchor.MiddleCenter);
            MissionStatus=view.Label(Root,"Selected expedition status",layout.regionMissionRect,null,layout.smallSize,TextAnchor.MiddleCenter);
            Fit(Permit,layout.regionRosterMinimumFontSize);Fit(MissionStatus,layout.regionRosterMinimumFontSize);
            rosterHeading=view.Label(Root,"Region creature heading",layout.regionRosterHeadingRect,null,layout.smallSize,TextAnchor.MiddleRight);
            rosterHeading.color=ExhibitionSkinDefinition.Current.palette.gold;Fit(rosterHeading,layout.regionRosterMinimumFontSize);
            Previous=view.Button(Root,"Previous region creatures",layout.regionPreviousRect,()=>ChangePage(-1),"<");
            Next=view.Button(Root,"Next region creatures",layout.regionNextRect,()=>ChangePage(1),">");
            UIHoverTooltip.Attach(Previous,"progression.management.previous_page");UIHoverTooltip.Attach(Next,"progression.management.next_page");
            pageCaption=view.Label(Root,"Region creatures page",layout.regionPageRect,null,layout.smallSize,TextAnchor.MiddleCenter);
            int columns=Mathf.Max(1,layout.regionRosterColumns),rows=Mathf.Max(1,layout.regionRosterRows);
            names=new Text[columns*rows];icons=new Image[names.Length];creatureLinks=new Button[names.Length];
            var area=layout.regionRosterRect;var gap=layout.regionRosterGap;
            float width=Mathf.Max(1,(area.width-gap.x*(columns-1))/columns),height=Mathf.Max(1,(area.height-gap.y*(rows-1))/rows);
            float iconSize=Mathf.Min(layout.regionRosterIconSize,height),indent=iconSize+layout.regionRosterIconGap;
            for(int i=0;i<names.Length;i++)
            {
                float x=area.x+i%columns*(width+gap.x),y=area.y+i/columns*(height+gap.y);
                int slot=i;
                var button=view.Button(Root,"Creature encyclopedia link "+i,new Rect(x,y,iconSize,height),()=>
                {int index=Page*PageSize+slot;if(index<species.Count)openCreature?.Invoke(species[index]);},"");
                button.interactable=openCreature!=null;creatureLinks[i]=button;UIHoverTooltip.Attach(button,"park.construction_palette.encyclopedia");
                icons[i]=view.Picture(button.transform,"Region creature symbol "+i,new Rect(3,(height-iconSize+6)*.5f,iconSize-6,iconSize-6),
                    layout.regionRosterIcon!=null?layout.regionRosterIcon:GameHudDefinition.Current.creatures);
                icons[i].color=ExhibitionSkinDefinition.Current.palette.gold;
                names[i]=view.Label(Root,"Region creature name "+i,new Rect(x+indent,y,width-indent,height),null,layout.bodySize,TextAnchor.MiddleLeft);
                Fit(names[i],layout.regionRosterMinimumFontSize);
            }
            empty=view.Label(Root,"Empty region roster",area,"expedition.view.empty_region",layout.smallSize,TextAnchor.MiddleLeft);Fit(empty,layout.regionRosterMinimumFontSize);
            var divider=view.Picture(Root,"Region mission divider",new Rect(layout.regionPermitRect.x-20,12,2,layout.regionRect.height-24),null);
            divider.color=ExhibitionSkinDefinition.Current.palette.gold;divider.preserveAspect=false;
        }
        private static void Fit(Text text,int minimum)
        {text.resizeTextForBestFit=true;text.resizeTextMaxSize=text.fontSize;text.resizeTextMinSize=Mathf.Min(minimum,text.fontSize);}
        public void Show(ExpeditionRegion region,bool access)
        {
            string id=region?.id;
            if(regionId!=id){regionId=id;Page=0;language=-1;}
            Set(Heading,region?.DisplayName??"");
            Set(Permit,region==null?"":access?Loc.Text("park.progression_presentation.expedition_permit_owned")
                :Loc.Format("park.progression_presentation.expedition_permit",region.accessCost));
            int current=17;
            foreach(string item in region?.species??Array.Empty<string>())current=unchecked(current*31+(item?.GetHashCode()??0));
            if(current!=signature||language!=Loc.Revision)
            {
                signature=current;language=Loc.Revision;species.Clear();var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(string item in region?.species??Array.Empty<string>())if(!string.IsNullOrWhiteSpace(item)&&seen.Add(item))species.Add(item);
                Page=Mathf.Clamp(Page,0,PageCount-1);RefreshRoster();
            }
        }
        private void ChangePage(int direction)
        {Page=Mathf.Clamp(Page+direction,0,PageCount-1);RefreshRoster();}
        private void RefreshRoster()
        {
            Set(rosterHeading,Loc.Format("expedition.view.creatures_heading",species.Count));
            bool paging=PageCount>1;Previous.gameObject.SetActive(paging);Next.gameObject.SetActive(paging);pageCaption.gameObject.SetActive(paging);
            Previous.interactable=Page>0;Next.interactable=Page+1<PageCount;Set(pageCaption,Loc.Format("amenity.ui.page",Page+1,PageCount));
            empty.gameObject.SetActive(species.Count==0);
            for(int i=0;i<names.Length;i++)
            {
                int index=Page*PageSize+i;bool visible=index<species.Count;
                names[i].gameObject.SetActive(visible);creatureLinks[i].gameObject.SetActive(visible);
                if(visible)Set(names[i],speciesName(species[index]));
            }
        }
        private void Set(Text text,string value)
        {if(text.text!=value)text.text=value;text.font=LocalizationFonts.For(layout.font,value);}
    }
}
