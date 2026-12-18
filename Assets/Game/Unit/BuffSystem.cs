using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>BuffConfig.Type 对应的效果类型。</summary>
    public enum BuffType
    {
        Revive = 1,
        SureJump = 2,
        TimeDouble = 3,
        StepDouble = 4,
    }

    /// <summary>单个道具格在 UI 上的显示数据。</summary>
    public class ItemSlotDisplay
    {
        public string Title;
        public string Subtitle;
        /// <summary>道具图标（ItemConfig.PhotoPath），为空时只显示文字。</summary>
        public Sprite Icon;
        public bool Empty;
        public bool Dimmed;
    }

    /// <summary>
    /// 单局道具栏：固定 3 个道具格，存放本局获得的道具（ItemConfig）。
    /// 道具栏数据为单局临时数据，不持久化。
    /// </summary>
    public class ItemInventory
    {
        public const int DefaultSlotCount = 3;

        readonly ItemConfig[] slots;

        public int SlotCount
        {
            get { return slots.Length; }
        }

        public ItemInventory() : this(DefaultSlotCount)
        {
        }

        public ItemInventory(int slotCount)
        {
            slots = new ItemConfig[Mathf.Clamp(slotCount, 1, 6)];
        }

        public ItemConfig Get(int index)
        {
            if (index < 0 || index >= slots.Length)
            {
                return null;
            }

            return slots[index];
        }

        public int EmptySlotCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool HasItem(int itemId)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && slots[i].Id == itemId)
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasBuff(int buffId)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && slots[i].BuffId == buffId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>把道具放入第一个空位，返回所在格子下标；没有空位返回 -1。</summary>
        public int Add(ItemConfig item)
        {
            if (item == null)
            {
                return -1;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null)
                {
                    slots[i] = item;
                    return i;
                }
            }

            return -1;
        }

        /// <summary>把道具放入指定格子（用于开局赠送复活道具到第一格）。</summary>
        public bool SetSlot(int index, ItemConfig item)
        {
            if (index < 0 || index >= slots.Length)
            {
                return false;
            }

            slots[index] = item;
            return true;
        }

        public ItemConfig RemoveAt(int index)
        {
            if (index < 0 || index >= slots.Length)
            {
                return null;
            }

            ItemConfig item = slots[index];
            slots[index] = null;
            return item;
        }

        public int FindSlotByBuffType(BuffType type, List<BuffConfig> buffConfigs)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                ItemConfig item = slots[i];
                if (item == null)
                {
                    continue;
                }

                BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, item.BuffId);
                if (buff != null && buff.Type == (int)type)
                {
                    return i;
                }
            }

            return -1;
        }

        public int CountByBuffType(BuffType type, List<BuffConfig> buffConfigs)
        {
            int count = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                ItemConfig item = slots[i];
                if (item == null)
                {
                    continue;
                }

                BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, item.BuffId);
                if (buff != null && buff.Type == (int)type)
                {
                    count++;
                }
            }

            return count;
        }

        public void Clear()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = null;
            }
        }
    }
}
