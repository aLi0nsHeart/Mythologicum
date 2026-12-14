using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Art Deco skin around existing inspector controls; their layout and simulation remain independent.</summary>
    public sealed class UtilityPanelArt : MonoBehaviour
    {
        public UtilityPanelDefinition Definition {get;private set;}
        private RectTransform art,header,crestRect;
        private LoadingScreenRoundedGraphic backing,outline,hairline,headerFill,headerOutline;
        private RawImage texture,headerTexture;
        private Sprite crest;
        public static UtilityPanelArt Attach(GameObject panel)
        {
            var view=panel.AddComponent<UtilityPanelArt>();view.Build();return view;
        }
        private void Build()
        {
            Definition=UtilityPanelDefinition.Current;
            art=ManagementWidgets.Rect(transform,"Art Deco utility artwork",Vector2.zero,Vector2.one);art.SetAsFirstSibling();
            backing=Shape(art,"Opaque utility backing",ExhibitionSkinDefinition.Current.palette.recess,Definition.cornerRadius);
            var mask=Shape(art,"Utility pattern mask",Color.white,Definition.cornerRadius-3);mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            texture=Pattern(mask.transform,"Teal utility pattern",ExhibitionSkinDefinition.Current.palette.pattern,new Rect(0,0,1,1),ExhibitionSkinDefinition.Current.palette.teal);
            outline=Shape(art,"Utility gold surround",ExhibitionSkinDefinition.Current.palette.gold,Definition.cornerRadius,Definition.trim);
            hairline=Shape(art,"Inset utility hairline",ExhibitionSkinDefinition.Current.palette.gold,Definition.cornerRadius-5,1);
            header=ManagementWidgets.Rect(art,"Utility heading plaque",Vector2.zero,Vector2.one);
            headerFill=Shape(header,"Utility heading backing",ExhibitionSkinDefinition.Current.palette.recess,16);
            var headMask=Shape(header,"Utility heading mask",Color.white,16);headMask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            headerTexture=Pattern(headMask.transform,"Blue utility heading",ExhibitionSkinDefinition.Current.palette.bluePattern,new Rect(.08f,.02f,.84f,.60f),Color.white);
            headerOutline=Shape(header,"Utility heading gold trim",ExhibitionSkinDefinition.Current.palette.gold,16,2);
            if(Definition.crest!=null)
            {
                var source=Definition.crest;var r=source.rect;
                crest=Sprite.Create(source.texture,new Rect(r.x+r.width*.015625f,r.y,r.width*.96875f,r.height*.8359375f),Vector2.one*.5f,source.pixelsPerUnit);
                crest.hideFlags=HideFlags.HideAndDontSave;
                crestRect=ManagementWidgets.Rect(art,"Utility crest",Vector2.zero,new Vector2(100,43));
                var image=crestRect.gameObject.AddComponent<Image>();image.sprite=crest;image.preserveAspect=true;image.raycastTarget=false;UIThemeElement.Mark(image.gameObject,UIThemeRole.Ignore);
            }
        }
        private LoadingScreenRoundedGraphic Shape(Transform parent,string name,Color color,float radius,float stroke=0)
        {
            var shape=ManagementWidgets.Rect(parent,name,Vector2.zero,Vector2.one).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.radius=radius;shape.outline=stroke;shape.color=color;shape.raycastTarget=false;UIThemeElement.Mark(shape.gameObject,UIThemeRole.Ignore);Stretch(shape.rectTransform);return shape;
        }
        private RawImage Pattern(Transform parent,string name,Sprite source,Rect crop,Color tint)
        {
            var image=ManagementWidgets.Rect(parent,name,Vector2.zero,Vector2.one).gameObject.AddComponent<RawImage>();
            image.texture=source!=null?source.texture:null;image.uvRect=crop;image.color=tint;image.raycastTarget=false;UIThemeElement.Mark(image.gameObject,UIThemeRole.Ignore);Stretch(image.rectTransform);return image;
        }
        private static void Stretch(RectTransform target,float margin=0)
        {target.anchorMin=Vector2.zero;target.anchorMax=Vector2.one;target.offsetMin=Vector2.one*margin;target.offsetMax=-Vector2.one*margin;}
        private static void Place(RectTransform target,Rect area)
        {target.anchorMin=target.anchorMax=target.pivot=new Vector2(0,1);target.anchoredPosition=new Vector2(area.x,-area.y);target.sizeDelta=area.size;}
        private static void Cover(RawImage image,Rect crop)
        {
            if(image.texture==null)return;
            float source=image.texture.width*crop.width/(image.texture.height*crop.height),target=image.rectTransform.rect.width/Mathf.Max(1,image.rectTransform.rect.height);
            float width=crop.width*Mathf.Min(1,target/source),height=crop.height*Mathf.Min(1,source/target);
            image.uvRect=new Rect(crop.x+(crop.width-width)*.5f,crop.y+(crop.height-height)*.5f,width,height);
        }
        public void Refresh(Vector2 size)
        {
            Place(art,new Rect(Vector2.zero,size));
            Stretch(backing.rectTransform);Stretch(outline.rectTransform);Stretch(hairline.rectTransform,7);
            var heading=Definition.headerRect;heading.width+=size.x;Place(header,heading);
            Stretch(headerFill.rectTransform);Stretch(headerOutline.rectTransform);
            Cover(texture,new Rect(0,0,1,1));Cover(headerTexture,new Rect(.08f,.02f,.84f,.60f));
            if(crestRect!=null)Place(crestRect,new Rect(size.x*.5f-50,Definition.crestTop,100,43));
        }
        private void OnDestroy(){if(crest!=null)Destroy(crest);}
    }
}
