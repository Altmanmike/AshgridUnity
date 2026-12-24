using UnityEngine;

namespace Ashgrid
{
    /// <summary>Le levier qui met une <see cref="StatePuzzle"/> à l'épreuve (lâcher la vapeur dans les conduites).</summary>
    public class StateLever : Interactable
    {
        public StatePuzzle puzzle;
        public string prompt = "Lâcher la vapeur";
        [TextArea] public string doneMessage = "C'est fait.";

        public override string Prompt => puzzle && puzzle.Done ? "Examiner" : prompt;

        public override void Interact(Player p)
        {
            if (!puzzle) return;
            if (puzzle.Done) { Say(doneMessage); return; }
            Seen(puzzle.saveId);
            puzzle.Try(p);
        }
    }
}
