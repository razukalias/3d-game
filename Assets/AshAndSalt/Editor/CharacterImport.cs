using UnityEditor;

namespace AshAndSalt.EditorTools
{
    /// <summary>Sets up every model in Resources/Characters so its animations can be played by name.</summary>
    public class CharacterImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Resources/Characters/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.materialImportMode = ModelImporterMaterialImportMode.None; // materials are made by CharacterView
            importer.importCameras = false;
            importer.importLights = false;
        }
    }
}
