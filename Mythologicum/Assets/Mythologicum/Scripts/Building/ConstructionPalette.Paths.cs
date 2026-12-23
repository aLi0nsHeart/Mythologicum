using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    public sealed partial class ConstructionPalette
    {
        private readonly List<KeyValuePair<PathTypeSettings,Button>> pathTypeButtons=new List<KeyValuePair<PathTypeSettings,Button>>();
        public void ConfigurePathTypes(Action<PathKind> choose)
        {
            hudButtons.Clear();hudSignature=0;
            pathChoice.onClick.RemoveAllListeners();pathChoice.onClick.AddListener(()=>{Close();choose(PathKind.Basic);});
            foreach(var pair in pathTypeButtons)UnityEngine.Object.Destroy(pair.Value.gameObject);pathTypeButtons.Clear();
            foreach(var settings in PathTypeDefinition.Current.paths)
            {
                if(settings.kind==PathKind.Basic)continue;
                var button=MakeButton(buttonTemplate,groups[ConstructionCategory.Paths].transform,settings.name,Vector2.zero,()=>{Close();choose(settings.kind);},true,stableName:settings.kind+" path");
                pathTypeButtons.Add(new KeyValuePair<PathTypeSettings,Button>(settings,button));
            }
        }
    }
    public sealed partial class BuildModeController {private PathKind selectedPathKind;}
}
