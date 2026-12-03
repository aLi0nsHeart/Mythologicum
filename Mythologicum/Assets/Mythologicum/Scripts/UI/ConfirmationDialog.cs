using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>One modal confirmation style for quitting, loading, overwriting and deleting.</summary>
    public sealed class ConfirmationDialog : MonoBehaviour
    {
        public Button ConfirmButton {get;private set;}
        public Button CancelButton {get;private set;}
        public GameObject PreviousSelection {get;private set;}
        public RectTransform Window {get;private set;}
        private ArtDecoSettingsControls controls;
        private bool resolved;
        public static ConfirmationDialog Create(Transform host,string name,string question,Action confirm,Action cancel,
            string confirmName="Confirm",string cancelName="Cancel",object[] arguments=null,Vector2? preferredSize=null)
        {
            var definition=UtilityPanelDefinition.Current;
            var root=ManagementWidgets.Rect(host,name,Vector2.zero,Vector2.zero);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            var shield=root.gameObject.AddComponent<Image>();shield.color=new Color(0,0,0,definition.modalDarkening);UIThemeElement.Mark(root.gameObject,UIThemeRole.Ignore);
            var view=root.gameObject.AddComponent<ConfirmationDialog>();
            view.PreviousSelection=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            var size=preferredSize??definition.confirmationSize;
            view.Window=ManagementWidgets.Rect(root,"Art Deco confirmation",Vector2.zero,size);
            view.Window.anchorMin=view.Window.anchorMax=view.Window.pivot=Vector2.one*.5f;
            UtilityPanelArt.Attach(view.Window.gameObject).Refresh(size);
            var title=ManagementWidgets.Label(view.Window,"Confirmation title",new Vector2(26,22),new Vector2(size.x-52,46),28);
            title.font=definition.font;title.alignment=TextAnchor.MiddleCenter;Loc.Set(title,"ui.confirmation.title");UIThemeElement.Mark(title.gameObject,UIThemeRole.Heading);
            var message=ManagementWidgets.Label(view.Window,"Confirmation question",new Vector2(32,94),new Vector2(size.x-64,size.y-184),definition.confirmationFontSize);
            message.font=LocalizationFonts.For(definition.font,Loc.Text(question));message.color=definition.text;message.alignment=TextAnchor.MiddleCenter;
            message.supportRichText=false;message.verticalOverflow=VerticalWrapMode.Truncate;message.resizeTextForBestFit=true;
            message.resizeTextMaxSize=definition.confirmationFontSize;message.resizeTextMinSize=20;
            Loc.Set(message,question,arguments??Array.Empty<object>());UIThemeElement.Mark(message.gameObject,UIThemeRole.Ignore);
            view.controls=new ArtDecoSettingsControls(OptionsMenuDefinition.Current);
            float width=(size.x-88)*.5f;
            view.CancelButton=view.controls.Button(view.Window,cancelName,"ui.pause.cancel",new Rect(32,size.y-76,width,50),()=>view.Resolve(cancel),OptionsMenuDefinition.Current.tabLeft);
            view.ConfirmButton=view.controls.Button(view.Window,confirmName,"ui.pause.confirm",new Rect(size.x*.5f+12,size.y-76,width,50),()=>view.Resolve(confirm),OptionsMenuDefinition.Current.tabRightSelected);
            view.Fit();UILayoutElement.Attach(view.Window).RefreshLayout=view.Fit;
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(view.CancelButton.gameObject);
            UIThemeApplicator.ApplyAll(host.GetComponentInParent<Canvas>());return view;
        }
        private void Resolve(Action action)
        {if(resolved)return;resolved=true;ConfirmButton.interactable=CancelButton.interactable=false;action?.Invoke();}
        private void Fit()
        {
            var parent=transform.parent as RectTransform;if(parent==null)return;
            var size=Window.sizeDelta;
            Window.localScale=Vector3.one*Mathf.Max(.1f,Mathf.Min(1,(parent.rect.width-40)/size.x,(parent.rect.height-60)/size.y));
        }
        private void OnDestroy()=>controls?.Dispose();
    }
}
