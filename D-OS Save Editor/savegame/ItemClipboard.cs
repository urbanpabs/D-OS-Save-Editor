using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace D_OS_Save_Editor
{
    /// <summary>
    /// In-app clipboard for copying items and item attributes between characters.
    /// </summary>
    public static class ItemClipboard
    {
        private static Item _item;
        private static Item _attributes;

        public static bool HasItem => _item != null;
        public static bool HasAttributes => _attributes != null;

        public static void CopyItem(Item item)
        {
            if (item == null) return;
            _item = item.DeepClone();
        }

        public static Item GetItemSnapshot()
        {
            return _item?.DeepClone();
        }

        public static void CopyAttributes(Item item)
        {
            if (item == null) return;
            _attributes = item.DeepClone();
        }

        public static Item GetAttributesSnapshot()
        {
            return _attributes?.DeepClone();
        }

        public static void Clear()
        {
            _item = null;
            _attributes = null;
        }
    }

    /// <summary>
    /// XML-level item copy operations. Working on the raw item XML keeps every field
    /// (including nested Stats / PermanentBoost / Generation data) intact.
    /// </summary>
    public static class ItemOperations
    {
        private static readonly string[] AttributeCopyIds =
        {
            "ItemType", "LockLevel", "Vitality", "MaxVitalityPatchCheck",
            "MaxDurabilityPatchCheck", "IsGenerated"
        };

        /// <summary>
        /// Create a new pending copy of <paramref name="source"/> for the target player's inventory.
        /// </summary>
        public static Item CreateCopyForPlayer(Item source, Player target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (target == null) throw new ArgumentNullException(nameof(target));

            var copy = source.DeepClone();
            copy.Parent = target.InventoryId;
            copy.Slot = target.ReserveEmptySlot();
            var owner = GetTargetOwner(target, source);
            if (!string.IsNullOrWhiteSpace(owner))
                copy.Owner = owner;
            copy.ItemXmlNodeIdx = -1;

            if (string.IsNullOrWhiteSpace(copy.RawXml))
                throw new InvalidOperationException("The item does not contain raw XML data and cannot be copied.");

            copy.SyncRawXmlFromModel();
            return copy;
        }

        /// <summary>
        /// Add a copy of <paramref name="source"/> to the target player's inventory and record it
        /// as a pending insertion for the next save.
        /// </summary>
        public static Item AddItemCopy(Player target, Item source)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            var copy = CreateCopyForPlayer(source, target);
            var items = target.Items != null ? new List<Item>(target.Items) : new List<Item>();
            items.Add(copy);
            target.Items = items.ToArray();
            target.ItemChanges[copy.Slot] = new ItemChange(copy, ChangeType.Copy);
            return copy;
        }

        /// <summary>
        /// Copy the stats / generation / rarity attributes of <paramref name="source"/> onto
        /// <paramref name="target"/>, preserving the target's base item identity and placement.
        /// </summary>
        public static Item CreateCopyWithAttributes(Item source, Item target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (string.IsNullOrWhiteSpace(source.RawXml) || string.IsNullOrWhiteSpace(target.RawXml))
                throw new InvalidOperationException("One of the items does not contain raw XML data.");

            var srcDoc = new XmlDocument { PreserveWhitespace = true };
            srcDoc.LoadXml(source.RawXml);
            var srcRoot = srcDoc.DocumentElement;
            if (srcRoot == null)
                throw new InvalidOperationException("The source item XML is invalid.");

            var tgtDoc = new XmlDocument { PreserveWhitespace = true };
            tgtDoc.LoadXml(target.RawXml);
            var tgtRoot = tgtDoc.DocumentElement;
            if (tgtRoot == null)
                throw new InvalidOperationException("The target item XML is invalid.");

            // Copy the simple attributes from the source.
            foreach (var id in AttributeCopyIds)
                CopyOrRemoveAttribute(tgtDoc, tgtRoot, srcRoot, id);

            var srcItemType = GetAttributeValue(srcRoot, "ItemType") ?? source.ItemRarity.ToString();
            var tgtChildren = tgtRoot.SelectSingleNode("children") as XmlElement;
            if (tgtChildren == null)
            {
                tgtChildren = tgtDoc.CreateElement("children");
                tgtRoot.AppendChild(tgtChildren);
            }

            // Replace the Stats node (including nested PermanentBoost data) with the source's one.
            var srcStats = srcRoot.SelectSingleNode("children/node[@id='Stats']") as XmlElement;
            var tgtStats = tgtRoot.SelectSingleNode("children/node[@id='Stats']") as XmlElement;
            if (srcStats != null)
            {
                var statsClone = (XmlElement)tgtDoc.ImportNode(srcStats, true);
                Item.SetItemAttribute(tgtDoc, statsClone, "ItemType", srcItemType, "22");
                if (tgtStats != null)
                {
                    tgtChildren.ReplaceChild(statsClone, tgtStats);
                }
                else
                {
                    var existingGeneration = tgtChildren.SelectSingleNode("node[@id='Generation']");
                    if (existingGeneration != null)
                        tgtChildren.InsertBefore(statsClone, existingGeneration);
                    else
                        tgtChildren.AppendChild(statsClone);
                }
                tgtStats = statsClone;
            }
            else if (tgtStats != null)
            {
                tgtChildren.RemoveChild(tgtStats);
                tgtStats = null;
            }

            // Replace or remove the Generation node. Point it at the target's base stats name and
            // keep its level / rarity consistent with the copied attributes.
            var srcGeneration = srcRoot.SelectSingleNode("children/node[@id='Generation']") as XmlElement;
            var tgtGeneration = tgtRoot.SelectSingleNode("children/node[@id='Generation']") as XmlElement;
            if (srcGeneration != null)
            {
                var generationClone = (XmlElement)tgtDoc.ImportNode(srcGeneration, true);
                var targetStatsName = GetAttributeValue(tgtRoot, "Stats") ?? target.StatsName;
                Item.SetItemAttribute(tgtDoc, generationClone, "Base", targetStatsName, "22");
                Item.SetItemAttribute(tgtDoc, generationClone, "ItemType", srcItemType, "22");

                var level = tgtStats != null ? GetAttributeValue(tgtStats, "Level") : null;
                if (string.IsNullOrEmpty(level))
                    level = GetAttributeValue(srcGeneration, "Level");
                if (string.IsNullOrEmpty(level))
                    level = target.Stats?.Level ?? "1";
                Item.SetItemAttribute(tgtDoc, generationClone, "Level", level, "2");

                if (tgtGeneration != null)
                    tgtChildren.ReplaceChild(generationClone, tgtGeneration);
                else
                    tgtChildren.AppendChild(generationClone);
            }
            else if (tgtGeneration != null)
            {
                tgtChildren.RemoveChild(tgtGeneration);
            }

            var result = LsxParser.ParseItem(tgtDoc.DocumentElement);
            result.ItemXmlNodeIdx = target.ItemXmlNodeIdx;
            return result;
        }

        /// <summary>
        /// Record an edited item in the player's pending changes and update the in-memory list.
        /// If the item is a pending copy, update that copy instead of creating an unrelated Modify change.
        /// </summary>
        public static void RecordItemEdit(Player player, int itemIndex, Item modifiedItem)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (modifiedItem == null) throw new ArgumentNullException(nameof(modifiedItem));
            if (player.Items == null || itemIndex < 0 || itemIndex >= player.Items.Length)
                throw new ArgumentOutOfRangeException(nameof(itemIndex));

            if (player.ItemChanges.TryGetValue(modifiedItem.Slot, out var existing))
            {
                if (existing.ChangeType == ChangeType.Copy)
                    player.ItemChanges[modifiedItem.Slot] = new ItemChange(modifiedItem, ChangeType.Copy);
                else if (existing.ChangeType == ChangeType.Modify)
                    player.ItemChanges[modifiedItem.Slot] = new ItemChange(modifiedItem, ChangeType.Modify);
                else
                    player.ItemChanges[modifiedItem.Slot] = new ItemChange(modifiedItem, ChangeType.Modify);
            }
            else
            {
                player.ItemChanges.Add(modifiedItem.Slot, new ItemChange(modifiedItem, ChangeType.Modify));
            }

            player.Items[itemIndex] = modifiedItem;
        }

        private static string GetTargetOwner(Player target, Item source)
        {
            if (!string.IsNullOrWhiteSpace(target.Handle))
                return target.Handle;

            if (target.Items != null)
            {
                var existingOwner = target.Items
                    .Select(i => i?.Owner)
                    .FirstOrDefault(o => !string.IsNullOrWhiteSpace(o) && o != "0");
                if (!string.IsNullOrWhiteSpace(existingOwner))
                    return existingOwner;
            }

            return source?.Owner;
        }

        private static string GetAttributeValue(XmlNode node, string id)
        {
            var attributeNode = node?.SelectSingleNode($"attribute[@id='{id}']");
            return (attributeNode as XmlElement)?.GetAttribute("value");
        }

        private static void CopyOrRemoveAttribute(XmlDocument tgtDoc, XmlElement tgtRoot, XmlElement srcRoot, string id)
        {
            var srcAttr = srcRoot.SelectSingleNode($"attribute[@id='{id}']") as XmlElement;
            var tgtAttr = tgtRoot.SelectSingleNode($"attribute[@id='{id}']") as XmlElement;

            if (srcAttr == null)
            {
                if (tgtAttr != null)
                    tgtRoot.RemoveChild(tgtAttr);
                return;
            }

            var value = srcAttr.GetAttribute("value");
            var type = srcAttr.GetAttribute("type");

            if (tgtAttr == null)
            {
                tgtAttr = tgtDoc.CreateElement("attribute");
                tgtAttr.SetAttribute("id", id);
                tgtAttr.SetAttribute("value", value);
                if (!string.IsNullOrEmpty(type))
                    tgtAttr.SetAttribute("type", type);

                XmlNode insertBefore = null;
                foreach (XmlNode child in tgtRoot.ChildNodes)
                {
                    if (child.Name != "attribute")
                    {
                        insertBefore = child;
                        break;
                    }
                }
                if (insertBefore != null)
                    tgtRoot.InsertBefore(tgtAttr, insertBefore);
                else
                    tgtRoot.AppendChild(tgtAttr);
            }
            else
            {
                tgtAttr.SetAttribute("value", value);
                if (!string.IsNullOrEmpty(type))
                    tgtAttr.SetAttribute("type", type);
            }
        }
    }
}
