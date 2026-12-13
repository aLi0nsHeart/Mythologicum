using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Shared artwork around the existing building controls; no simulation ownership.</summary>
    public sealed class BuildingPopupPresentation : MonoBehaviour
    {
        public BuildingPopupDefinition Definition { get; private set; }
        public RectTransform Content { get; private set; }
        public RectTransform Header { get; private set; }
        public RectTransform ProfitContent { get; private set; }
        public Button CloseButton { get; private set; }
        private RectTransform canvasRect;
        private readonly List<Sprite> sprites = new List<Sprite>();
        private GameObject emblem;
        private GameObject statusBadge;
        public static BuildingPopupPresentation Attach(GameObject root, Action close, BuildingPopupDefinition definition = null)
        {
            var view=root.AddComponent<BuildingPopupPresentation>(); view.Definition=definition; view.Build(close); return view;
        }
        private void Build(Action close)
        {
            if(Definition==null) Definition=BuildingPopupDefinition.Current;
            if(Definition==null) throw new InvalidOperationException("The building popup definition is missing.");
            canvasRect=(RectTransform)GetComponentInParent<Canvas>().transform;
            LiveGameBackdrop.Attach(gameObject, Definition.blurRadius, Definition.backdropDarkening, Definition.maximumBackdropHeight);
            var rect=(RectTransform)transform; rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f); rect.sizeDelta=Definition.referenceSize;
            var background=GetComponent<Image>(); background.color=Color.clear; UIThemeElement.Mark(gameObject,UIThemeRole.Ignore);
            var popupFrame=Panel(transform,"Exhibition popup frame",new Rect(Vector2.zero,Definition.referenceSize),Definition.pattern,Definition.teal);
            popupFrame.Find("Backing").GetComponent<LoadingScreenRoundedGraphic>().raycastTarget=true;
            var crest=Image(transform,"Building popup crest",Definition.crestRect); crest.sprite=Crop(Definition.crest,new Rect(.015625f,0,.96875f,.8359375f)); crest.preserveAspect=true;
            Header=Panel(transform,"Building popup title plaque",Definition.headerRect,Definition.headerPattern,Color.white);
            ProfitContent=Panel(transform,"Building profit plaque",Definition.profitRect,null,Definition.recess);
            Content=ManagementWidgets.Rect(transform,"Building popup content",Definition.contentRect.position,Definition.contentRect.size);
            CloseButton=ActionButton(transform,"Close building information",Definition.closeRect,close,28);
            Loc.Set(CloseButton.GetComponentInChildren<Text>(),"ui.common.close");
            UIHoverTooltip.Attach(CloseButton,"ui.common.close"); RefreshLayout();
        }
        public void AddEmblem(Transform parent)
        {
            Panel(parent,"Building identity card",new Rect(Vector2.zero,Definition.identityRect.size),null,Definition.recess);
            emblem=Panel(parent,"Building emblem",Definition.emblemRect,DatabaseScreenDefinition.Current.actionPattern,DatabaseScreenDefinition.Current.actionTint).gameObject;
            statusBadge=Panel(parent,"Building operational status badge",Definition.statusBadgeRect,null,Definition.recess).gameObject;
        }
        public RectTransform StatusBadge => (RectTransform)statusBadge.transform;
        public void ShowEmblem(bool show) { if(emblem!=null)emblem.SetActive(show);if(statusBadge!=null)statusBadge.SetActive(show); }
        public void StyleLabel(Text text,int designedSize)
        {
            if(text.name=="Building name")designedSize=Definition.titleFontSize;
            if(text.name=="Building profit per minute")designedSize=Definition.profitFontSize;
            text.font=LocalizationFonts.For(Definition.font,text.text); text.fontSize=Mathf.RoundToInt(designedSize*Definition.fontScale); text.color=Definition.text;
            text.alignment=TextAnchor.MiddleLeft;
            text.supportRichText=false; text.verticalOverflow=VerticalWrapMode.Truncate;
            text.resizeTextForBestFit=true; text.resizeTextMaxSize=text.fontSize; text.resizeTextMinSize=Mathf.Max(10,text.fontSize-5);
            UIThemeElement.Mark(text.gameObject,UIThemeRole.Ignore);
        }
        public Button ActionButton(Transform parent,string name,Rect area,Action action,int size=20)
            => ArtDecoPatternButton.Create(parent,name,area,action,DatabaseScreenDefinition.Current,label=>StyleLabel(label,size),8);
        public void StyleButton(Button button)
        {
            UIThemeElement.Mark(button.gameObject,UIThemeRole.Ignore); UIIcon.Attach(button,UIIconKind.None);
            var image=button.GetComponent<Image>(); image.color=Color.clear;
            var text=button.GetComponentInChildren<Text>(); StyleLabel(text,text.fontSize);
            text.alignment=TextAnchor.MiddleCenter;
            button.targetGraphic=text;
            var colors=button.colors; colors.normalColor=Definition.text; colors.highlightedColor=colors.selectedColor=Color.white;
            colors.disabledColor=new Color(.4f,.4f,.36f,1); colors.colorMultiplier=1;button.colors=colors;
            var size=((RectTransform)button.transform).sizeDelta;
            var backing=Shape(button.transform,"Button backing",new Rect(Vector2.zero,size),Definition.recess,Definition.radius*.5f,0);
            backing.raycastTarget=true;backing.transform.SetAsFirstSibling();
            Outline(button.transform,"Button gold trim",new Rect(Vector2.zero,size),Definition.radius*.5f);
        }
        public void StyleRow(RectTransform row)
        { Panel(row,"Control row artwork",new Rect(0,0,row.rect.width,row.rect.height),null,Definition.recess).SetAsFirstSibling(); }
        public RectTransform Panel(Transform parent,string name,Rect area,Sprite pattern,Color tint)
        {
            var rect=ManagementWidgets.Rect(parent,name,area.position,area.size);
            var fill=Shape(rect,"Backing",new Rect(Vector2.zero,area.size),Definition.recess,Definition.radius,0);
            if(pattern!=null)
            {
                float inset=Mathf.Max(0,Definition.trim*.35f);
                var mask=Shape(rect,"Pattern mask",new Rect(Vector2.one*inset,area.size-Vector2.one*inset*2),Color.white,Mathf.Max(0,Definition.radius-inset),0);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                var picture=ManagementWidgets.Rect(mask.transform,"Pattern",Vector2.zero,area.size-Vector2.one*inset*2).gameObject.AddComponent<RawImage>();
                picture.texture=pattern.texture; picture.color=tint; picture.raycastTarget=false;
                var buttonStyle=DatabaseScreenDefinition.Current;
                var crop=pattern==Definition.headerPattern ? Definition.headerPatternCrop :
                    pattern==buttonStyle.actionPattern ? buttonStyle.actionCrop : new Rect(0,0,1,1);
                float aspect=area.width/Mathf.Max(1,area.height),source=pattern.texture.width*crop.width/(pattern.texture.height*crop.height);
                float width=Mathf.Min(1,aspect/source),height=Mathf.Min(1,source/aspect);
                picture.uvRect=new Rect(crop.x+crop.width*(1-width)*.5f,crop.y+crop.height*(1-height)*.5f,crop.width*width,crop.height*height);
                UIThemeElement.Mark(picture.gameObject,UIThemeRole.Ignore);
            }
            Outline(rect,"Gold trim",new Rect(Vector2.zero,area.size),Definition.radius); return rect;
        }
        private void Outline(Transform parent,string name,Rect rect,float radius) => Shape(parent,name,rect,Definition.gold,radius,Definition.trim);
        private LoadingScreenRoundedGraphic Shape(Transform parent,string name,Rect rect,Color color,float radius,float stroke)
        {
            var shape=ManagementWidgets.Rect(parent,name,rect.position,rect.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.color=color;shape.radius=radius;shape.outline=stroke;shape.raycastTarget=false;UIThemeElement.Mark(shape.gameObject,UIThemeRole.Ignore);return shape;
        }
        private Image Image(Transform parent,string name,Rect rect)
        {
            var image=ManagementWidgets.Rect(parent,name,rect.position,rect.size).gameObject.AddComponent<Image>();image.raycastTarget=false;
            UIThemeElement.Mark(image.gameObject,UIThemeRole.Ignore);return image;
        }
        private Sprite Crop(Sprite source,Rect crop)
        {
            if(source==null)return null;var r=source.rect;
            var sprite=Sprite.Create(source.texture,new Rect(r.x+r.width*crop.x,r.y+r.height*crop.y,r.width*crop.width,r.height*crop.height),new Vector2(.5f,.5f),source.pixelsPerUnit);
            sprite.hideFlags=HideFlags.HideAndDontSave;sprites.Add(sprite);return sprite;
        }
        public void RefreshLayout()
        {
            if(canvasRect==null)return;
            float scale=Mathf.Min(Definition.maximumScale,canvasRect.rect.width*Definition.screenFraction/Definition.referenceSize.x,
                canvasRect.rect.height*Definition.screenFraction/(Definition.referenceSize.y+50));
            transform.localScale=Vector3.one*Mathf.Max(.01f,scale);
        }
        private void LateUpdate()=>RefreshLayout();
        private void OnDestroy(){foreach(var sprite in sprites)if(sprite!=null)Destroy(sprite);}
    }
}
