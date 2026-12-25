using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrid
{
    [Serializable]
    public struct ItemStack
    {
        public ItemDefinition item;
        public int count;
        public ItemStack(ItemDefinition item, int count) { this.item = item; this.count = count; }
        public bool IsEmpty => item == null || count <= 0;
    }

    /// <summary>Cases d'objets : l'inventaire du héros (8), la malle (8), le coffre de la banalisée (24).</summary>
    [Serializable]
    public class ItemContainer
    {
        public string id;
        public string displayName;
        [SerializeField] ItemStack[] slots;

        public event Action Changed;

        public ItemContainer(string id, string displayName, int capacity)
        {
            this.id = id;
            this.displayName = displayName;
            slots = new ItemStack[Mathf.Max(1, capacity)];
        }

        public int Capacity => slots.Length;
        public ItemStack this[int i] => slots[i];

        public int CountOf(ItemDefinition item)
        {
            int n = 0;
            foreach (var s in slots) if (s.item == item) n += s.count;
            return n;
        }

        public bool Has(ItemDefinition item, int count = 1) => item && CountOf(item) >= count;

        /// <summary>Combien de cet objet peuvent encore entrer.</summary>
        public int RoomFor(ItemDefinition item)
        {
            if (!item) return 0;
            int room = 0;
            foreach (var s in slots)
                if (s.IsEmpty) room += item.maxStack;
                else if (s.item == item) room += Mathf.Max(0, item.maxStack - s.count);
            return room;
        }

        /// <summary>Range ce qui entre ; rend ce qui reste.</summary>
        public int Add(ItemDefinition item, int count)
        {
            if (!item || count <= 0) return count;
            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (slots[i].item != item || slots[i].count >= item.maxStack) continue;
                int k = Mathf.Min(count, item.maxStack - slots[i].count);
                slots[i].count += k;
                count -= k;
            }
            for (int i = 0; i < slots.Length && count > 0; i++)
            {
                if (!slots[i].IsEmpty) continue;
                int k = Mathf.Min(count, item.maxStack);
                slots[i] = new ItemStack(item, k);
                count -= k;
            }
            Changed?.Invoke();
            return count;
        }

        /// <summary>Retire jusqu'à count exemplaires ; rend combien ont été retirés.</summary>
        public int Remove(ItemDefinition item, int count)
        {
            int removed = 0;
            for (int i = slots.Length - 1; i >= 0 && removed < count; i--)
            {
                if (slots[i].item != item) continue;
                int k = Mathf.Min(count - removed, slots[i].count);
                slots[i].count -= k;
                removed += k;
                if (slots[i].count <= 0) slots[i] = default;
            }
            if (removed > 0) Changed?.Invoke();
            return removed;
        }

        public int RemoveAt(int slot, int count)
        {
            if (slot < 0 || slot >= slots.Length || slots[slot].IsEmpty) return 0;
            int k = Mathf.Min(count, slots[slot].count);
            slots[slot].count -= k;
            if (slots[slot].count <= 0) slots[slot] = default;
            Changed?.Invoke();
            return k;
        }

        /// <summary>L'ordre du tri : armes, munitions, soins, piles, matériaux, puis objets d'énigme.</summary>
        static int Rank(ItemDefinition it) => it.isKey && it.use == ItemUse.None ? 5 : it.use switch
        {
            ItemUse.Weapon => 0, ItemUse.Ammo => 1, ItemUse.Heal => 2, ItemUse.Battery => 3, _ => it.maxStack == 1 && !it.isKey ? 0 : 4,
        };

        /// <summary>Regroupe les piles d'un même objet, range par genre puis par nom, et laisse les cases vides à la fin.</summary>
        public void Sort()
        {
            var all = new List<ItemStack>();
            foreach (var s in Stacks())
            {
                int left = s.count;
                for (int i = 0; i < all.Count && left > 0; i++)
                {
                    if (all[i].item != s.item) continue;
                    int k = Mathf.Min(left, Mathf.Max(0, s.item.maxStack - all[i].count));
                    all[i] = new ItemStack(s.item, all[i].count + k);
                    left -= k;
                }
                if (left > 0) all.Add(new ItemStack(s.item, left));
            }
            all.Sort((a, b) =>
            {
                int d = Rank(a.item).CompareTo(Rank(b.item));
                if (d == 0) d = string.Compare(Loc.T(a.item.displayName), Loc.T(b.item.displayName), StringComparison.CurrentCultureIgnoreCase);
                if (d == 0) d = string.CompareOrdinal(a.item.id, b.item.id);
                return d != 0 ? d : b.count.CompareTo(a.count);   // la pile la plus pleine d'abord
            });
            for (int i = 0; i < slots.Length; i++) slots[i] = i < all.Count ? all[i] : default;
            Changed?.Invoke();
        }

        public void Clear()
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = default;
            Changed?.Invoke();
        }

        /// <summary>Déplace une case vers un autre rangement (tout ce qui entre).</summary>
        public int MoveTo(int slot, ItemContainer other)
        {
            if (slot < 0 || slot >= slots.Length || slots[slot].IsEmpty || other == null) return 0;
            var s = slots[slot];
            int left = other.Add(s.item, s.count);
            int moved = s.count - left;
            if (moved > 0) RemoveAt(slot, moved);
            return moved;
        }

        // --- sauvegarde ---------------------------------------------------------

        [Serializable] public struct SlotData { public string item; public int count; }
        [Serializable] public class Data { public string id; public List<SlotData> slots = new(); }

        public Data ToData()
        {
            var d = new Data { id = id };
            foreach (var s in slots) d.slots.Add(new SlotData { item = s.IsEmpty ? "" : s.item.id, count = s.IsEmpty ? 0 : s.count });
            return d;
        }

        public void FromData(Data d, ItemDatabase db)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = default;
                if (d == null || i >= d.slots.Count) continue;
                var it = db ? db.Get(d.slots[i].item) : null;
                if (it && d.slots[i].count > 0) slots[i] = new ItemStack(it, d.slots[i].count);
            }
            Changed?.Invoke();
        }

        public IEnumerable<ItemStack> Stacks() { foreach (var s in slots) if (!s.IsEmpty) yield return s; }
    }
}
