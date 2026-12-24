using System;
using UnityEngine;

namespace Ashgrid
{
    /// <summary>L'inventaire du héros : 12 cases, combinaisons, objets d'énigme qui ne se jettent pas.</summary>
    public class Inventory : MonoBehaviour
    {
        public ItemContainer Bag { get; private set; }
        public event Action Changed;

        void Awake()
        {
            var gm = GameManager.Instance;
            int cap = gm && gm.tuning ? gm.tuning.slots : 12;
            Bag = new ItemContainer("inventaire", "INVENTAIRE", cap);
            Bag.Changed += () => Changed?.Invoke();
        }

        public int Count(ItemDefinition item) => Bag.CountOf(item);
        public bool Has(ItemDefinition item, int n = 1) => Bag.Has(item, n);
        public int Add(ItemDefinition item, int n) => Bag.Add(item, n);
        public int Take(ItemDefinition item, int n) => Bag.Remove(item, n);

        public bool CanDiscard(int slot) => slot >= 0 && slot < Bag.Capacity && !Bag[slot].IsEmpty && !Bag[slot].item.isKey;

        public bool Discard(int slot)
        {
            if (!CanDiscard(slot)) return false;
            Bag.RemoveAt(slot, Bag[slot].count);
            return true;
        }

        /// <summary>Combine deux cases. Rend le message à afficher.</summary>
        public string Combine(int slotA, int slotB, RecipeBook book)
        {
            if (slotA == slotB || slotA < 0 || slotB < 0 || slotA >= Bag.Capacity || slotB >= Bag.Capacity) return null;
            var a = Bag[slotA].item; var b = Bag[slotB].item;
            if (!a || !b) return null;
            var r = book ? book.Find(a, b) : null;
            if (r == null || !r.result) return book ? book.FailureMessage(a, b) : "Ça ne va pas ensemble.";
            // les deux cases se libèrent si les piles sont à 1 ; sinon il faut une place
            bool frees = Bag[slotA].count == 1 || Bag[slotB].count == 1;
            if (!frees && Bag.RoomFor(r.result) < 1) return "Plus de place pour le résultat.";
            Bag.RemoveAt(slotA, 1);
            Bag.RemoveAt(slotB, 1);
            Bag.Add(r.result, 1);
            return r.message;
        }
    }
}
