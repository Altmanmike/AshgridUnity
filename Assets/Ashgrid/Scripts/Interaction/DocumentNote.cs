using UnityEngine;

namespace Ashgrid
{
    /// <summary>Un document punaisé ou posé sur un bureau : il s'ouvre à la lecture, il reste en place.</summary>
    public class DocumentNote : Interactable
    {
        public DocumentDefinition document;
        public override string Prompt => "Lire";

        public override void Interact(Player p)
        {
            if (!document || !GM) return;
            GM.Flags.Set("lu:" + document.id);
            GM.OpenDocument(document);
        }
    }
}
