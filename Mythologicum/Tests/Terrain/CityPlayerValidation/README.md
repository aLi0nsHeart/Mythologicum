Standalone city rendering regression — Unity 6000.0.74f1, Windows x64, Direct3D 11.

Reproduction: a non-Development PC player retained only the non-instanced program for both city shaders. The tram/crowd materials were created dynamically, so automatic instancing stripping could not see their use. Adding shaders to Always Included did not preserve the instanced programs either.

Fix: serialized Resources/Terrain/CitySceneryMaterial.mat and CityPeopleMaterial.mat enable GPU instancing. Runtime city materials clone them. Both shader programs now survive automatic stripping, without a global Keep All setting.

Before-ShaderVariants.txt and After-ShaderVariants.txt show one versus two retained variants per shader stage. Before-Player.txt records the reproduced failure; After-Player.txt records the successful standalone pixel comparisons and low-quality checks. The fixed player visibly changed 2,771 tram pixels and 379 pedestrian pixels in the isolated images. Screenshots were inspected at LocalCache/SaveValidation/CityPlayer/CityPlayer-Tram.png and CityPlayer-People.png.

Harness: copy Tests/Terrain/Unity/CityAmbiencePlayerBuild.cs to the disposable project's Assets/Editor, and CityAmbiencePlayerSmoke.cs to its Assets. Run CityAmbiencePlayerBuild.Build in Unity batch mode, then run its CityPlayer/CityPlayer.exe with --city-smoke and graphics enabled (do not use -nographics). The harness stays outside the production Assets tree and uses separate validation preferences.
