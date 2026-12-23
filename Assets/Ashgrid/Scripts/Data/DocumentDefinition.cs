using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un document à lire (carnet, note, registre). {NOM}, {TITRE}, {E} et {IL} suivent le héros.</summary>
    [CreateAssetMenu(menuName = "Ashgrid/Document", fileName = "Document")]
    public class DocumentDefinition : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea(6, 20)] public string text;
    }
}
