using D_OS_Save_Editor.Properties;
using D_OS_Save_Editor.savegame;
using LSLib.Granny;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using System.Xml.XPath;

namespace D_OS_Save_Editor
{

    [SuppressMessage("ReSharper", "PossibleNullReferenceException")]
    [SuppressMessage("ReSharper", "AssignNullToNotNullAttribute")]
    public class LsxParser
    {
        #region read file
        public static List<string> GenerationBoostCollector;
        public static List<string> StatsBoostsCollector;

        public static Player[] ParsePlayer(XmlDocument doc)
        {
            GenerationBoostCollector = new List<string>();
            StatsBoostsCollector = new List<string>();
            
            // find player data
            var playerData = doc.DocumentElement.SelectNodes("//*[@id='PlayerData']");

            if (playerData == null)
                throw new XmlException("Unable to find any player data in the savegame.");

            var players = new Player[playerData.Count];
            Parallel.For(0, playerData.Count, i =>
            {
                try
                {
                    players[i] = ParsePlayer(playerData[i]);
                }
                catch (Exception e)
                {
                    throw new PlayerParserException(e, playerData[i]);
                }

                // now we have the inventory id, we can get items
                var inventoryData =
                    doc.DocumentElement.SelectNodes($"//attribute [@id='Parent'] [@value='{players[i].InventoryId}']");
                if (inventoryData == null)
                    return;

                players[i].Items = new Item[inventoryData.Count];
                //var notAnItemIdx = new List<int>();
                var notAnItemIdx = new ConcurrentQueue<int>();
                Parallel.For(0, inventoryData.Count, j =>
                {
                    Item item;
                    try
                    {
                        item = ParseItem(inventoryData[j].ParentNode);
                        item.ItemXmlNodeIdx = j;
                    }
                    catch (ObjectNullException)
                    {
                        notAnItemIdx.Enqueue(j);
                        return;
                    }
                    catch (Exception e)
                    {
                        throw new ItemParserException(e, inventoryData[j].ParentNode);
                    }

                    players[i].Items[j] = item;
                    players[i].SlotsOccupation[int.Parse(item.Slot)] = true;
                });

                if (notAnItemIdx.Count == 0) return;

                // remove not an item entry
                var items = new List<Item>(players[i].Items);
                var list = notAnItemIdx.ToList();
                list.Sort((a, b) => b.CompareTo(a));
                foreach (var idx in list)
                    items.RemoveAt(idx);
                players[i].Items = items.ToArray();
            });

            // Resolve each player's character handle. The game stores it in PartyManager's
            // Players list in the same order as PlayerData; fall back to an existing item owner.
            var partyHandles = doc.DocumentElement.SelectNodes(
                "//region[@id='PartyManager']//node[@id='Players']/children/node[@id='Character']/attribute[@id='Handle']");
            for (var i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                string handle = null;
                if (partyHandles != null && i < partyHandles.Count)
                    handle = (partyHandles[i] as XmlElement)?.GetAttribute("value");
                if (string.IsNullOrWhiteSpace(handle) || handle == "0")
                    handle = players[i].Items?.Select(it => it?.Owner)
                        .FirstOrDefault(o => !string.IsNullOrWhiteSpace(o) && o != "0");
                if (string.IsNullOrWhiteSpace(handle))
                    handle = players[i].Items?.Select(it => it?.Owner).FirstOrDefault();
                players[i].Handle = handle;
            }
            return players;
        }

        public static Player ParsePlayer(XmlNode node)
        {
            var player = new Player
            {
                MaxVitalityPatchCheck = node.ParentNode.ParentNode
                        .SelectSingleNode("attribute [@id='MaxVitalityPatchCheck']")?.Attributes[1].Value,
                Vitality = node.ParentNode.ParentNode
                        .SelectSingleNode("attribute [@id='Vitality']")?.Attributes[1].Value,
                InventoryId = node.ParentNode.ParentNode.SelectSingleNode("attribute [@id='Inventory']")
                        ?.Attributes[1].Value,

                Experience = node.ParentNode
                        .SelectSingleNode("node//attribute [@id='Experience']")?.Attributes[1].Value,
                Reputation = node.ParentNode
                        .SelectSingleNode("node//attribute [@id='Reputation']")?.Attributes[1].Value,

                AttributePoints =
                        node.SelectSingleNode("children//attribute [@id='AttributePoints']")
                            ?.Attributes[1].Value,
                AbilityPoints =
                        node.SelectSingleNode("children//attribute [@id='AbilityPoints']")
                            ?.Attributes[1].Value,
                TalentPoints = node.SelectSingleNode("children//attribute [@id='TalentPoints']")
                        ?.Attributes[1].Value,

                Name = node.SelectSingleNode("children//attribute [@id='Name']")?.Attributes[1].Value,
                Icon = node.SelectSingleNode("children//attribute [@id='Icon']")?.Attributes[1].Value,
                ClassType = node.SelectSingleNode("children//attribute [@id='ClassType']")?.Attributes[1]
                        .Value
            };

            var nodes = node.ParentNode.SelectNodes("node//node [@id='Skills']");
            for (var j = 0; j < nodes?.Count; j++)
            {
                player.Skills.Add(nodes[j].FirstChild.Attributes[1].Value,
                    nodes[j].ChildNodes[1].Attributes[1].Value == "True");
            }

            nodes = node.SelectNodes("children//node [@id='Attributes']");
            for (var j = 0; j < nodes?.Count; j++)
            {
                player.Attributes.Add(j, int.Parse(nodes[j].FirstChild.Attributes[1].Value));
            }

            nodes = node.SelectNodes("children//node [@id='Abilities']");
            for (var j = 0; j < nodes?.Count; j++)
            {
                player.Abilities.Add(j, int.Parse(nodes[j].FirstChild.Attributes[1].Value));
            }

            nodes = node.SelectNodes("children//node [@id='Talents']");
            for (var j = 0; j < nodes?.Count; j++)
            {
                player.Talents.Add(uint.Parse(nodes[j].FirstChild.Attributes[1].Value));
            }

            nodes = node.SelectNodes("children//node [@id='Traits']");
            for (var j = 0; j < nodes?.Count; j++)
            {
                player.Traits.Add(j, int.Parse(nodes[j].FirstChild.Attributes[1].Value));
            }

            if (player.Name == "")
                player.Name = "Henchman";

            return player;
        }

        public static Item ParseItem(XmlNode node)
        {
            var item = new Item
            {
                // Keep the full raw XML so copying / attribute copying preserves data the UI does not edit.
                RawXml = node.OuterXml
            };
#if DEBUG
                item.Xml = XmlUtilities.BeautifyXml(node);
#endif
            try
            {

                item.Flags = node.SelectSingleNode("attribute [@id='Flags']").Attributes[1].Value;
                item.IsKey = node.SelectSingleNode("attribute [@id='IsKey']").Attributes[1].Value;
                item.StatsName = node.SelectSingleNode("attribute [@id='Stats']").Attributes[1].Value;
                item.Parent = node.SelectSingleNode("attribute [@id='Parent']").Attributes[1].Value;
                item.Slot = node.SelectSingleNode("attribute [@id='Slot']").Attributes[1].Value;
                item.Amount = node.SelectSingleNode("attribute [@id='Amount']").Attributes[1].Value;
                item.IsGenerated = node.SelectSingleNode("attribute [@id='IsGenerated']").Attributes[1].Value;
                item.LockLevel = node.SelectSingleNode("attribute [@id='LockLevel']").Attributes[1].Value;
                item.Vitality = node.SelectSingleNode("attribute [@id='Vitality']").Attributes[1].Value;
                item.ItemType = node.SelectSingleNode("attribute [@id='ItemType']").Attributes[1].Value;
                item.MaxVitalityPatchCheck = node.SelectSingleNode("attribute [@id='MaxVitalityPatchCheck']").Attributes[1].Value;
                item.MaxDurabilityPatchCheck = node.SelectSingleNode("attribute [@id='MaxDurabilityPatchCheck']")?.Attributes[1].Value;
                item.Inventory = node.SelectSingleNode("attribute [@id='Inventory']")?.Attributes[1].Value;
                item.Owner = node.SelectSingleNode("attribute [@id='owner']")?.Attributes[1].Value;
            }
            catch (NullReferenceException e)
            {
                throw new ObjectNullException(e, "One or more item nodes are not found.");
            }

            // sort item
            if (item.IsKey == "True")
                item.ItemSort = ItemSortType.Key;
            else if (DataTable.GoldNames.Contains(item.StatsName.ToLower()))
                item.ItemSort = ItemSortType.Gold;
            else
            {
                var nameParts = item.StatsName.ToLower().Split('_');

                if (nameParts[0] == "wpn" &&
                    DataTable.ArrowTypeNames.Contains(nameParts[1]))
                    item.ItemSort = ItemSortType.Arrow;
                else
                    switch (nameParts[0])
                    {
                        case "item":
                            item.ItemSort = ItemSortType.Item;
                            break;
                        case "potion":
                            item.ItemSort = ItemSortType.Potion;
                            break;
                        case "arm":
                            item.ItemSort = ItemSortType.Armor;
                            break;
                        case "wpn":
                            item.ItemSort = ItemSortType.Weapon;
                            break;
                        case "skillbook":
                            item.ItemSort = ItemSortType.Skillbook;
                            break;
                        case "scroll":
                            item.ItemSort = ItemSortType.Scroll;
                            break;
                        case "grn":
                            item.ItemSort = ItemSortType.Granade;
                            break;
                        case "food":
                            item.ItemSort = ItemSortType.Food;
                            break;
                        case "fur":
                            item.ItemSort = ItemSortType.Furniture;
                            break;
                        case "loot":
                            item.ItemSort = ItemSortType.Loot;
                            break;
                        case "quest":
                            item.ItemSort = ItemSortType.Quest;
                            break;
                        case "tool":
                            item.ItemSort = ItemSortType.Tool;
                            break;
                        case "unique":
                            item.ItemSort = ItemSortType.Unique;
                            break;
                        case "book":
                            item.ItemSort = ItemSortType.Book;
                            break;
                        default:
                            item.ItemSort = ItemSortType.Other;
                            break;
                    }
            }

            // check if has generation
            var genNode = node.SelectSingleNode("children/node [@id='Generation']");
            if (genNode != null)
            {
                item.Generation = new Item.GenerationNode
                {
                    Base = genNode.SelectSingleNode("attribute [@id='Base']").Attributes[1].Value,
                    //ItemType = genNode.SelectSingleNode("attribute [@id='ItemType']").Attributes[1].Value,
                    //Level = genNode.SelectSingleNode("attribute [@id='Level']").Attributes[1].Value,
                    Random = genNode.SelectSingleNode("attribute [@id='Random']").Attributes[1].Value
                };
                var genBoostNodes = genNode.SelectNodes("children//attribute [@id='Object']");
                item.Generation.Boosts = new List<string>();
                foreach (XmlNode n in genBoostNodes)
                {
                    item.Generation.Boosts.Add(n.Attributes[1].Value);
                    if (GenerationBoostCollector != null && !GenerationBoostCollector.Contains(n.Attributes[1].Value))
                        GenerationBoostCollector.Add(n.Attributes[1].Value);
                }
            }

            // check if has stats
            var statsNode = node.SelectSingleNode("children/node [@id='Stats']");
            if (statsNode == null)
                return item;

            item.Stats = new Item.StatsNode
            {
                Durability = statsNode.SelectSingleNode("attribute [@id='Durability']").Attributes[1].Value,
                DurabilityCounter =
                    statsNode.SelectSingleNode("attribute [@id='DurabilityCounter']").Attributes[1].Value,
                RepairDurabilityPenalty = statsNode.SelectSingleNode("attribute [@id='RepairDurabilityPenalty']")
                    .Attributes[1].Value,
                Level = statsNode.SelectSingleNode("attribute [@id='Level']").Attributes[1].Value,
                Charges = statsNode.SelectSingleNode("attribute [@id='Charges']").Attributes[1].Value
            };
            var statsBoostNodes = statsNode.SelectNodes("children/node [@id='PermanentBoost']/attribute");
            item.Stats.PermanentBoost = new Dictionary<string, string>();
            foreach (XmlNode n in statsBoostNodes)
            {
                item.Stats.PermanentBoost[n.Attributes[0].Value] = n.Attributes[1].Value;
                if (StatsBoostsCollector != null && !StatsBoostsCollector.Contains($"{n.Attributes[0].Value}\t{n.Attributes[1].Value}"))
                    StatsBoostsCollector.Add($"{n.Attributes[0].Value}\t{n.Attributes[1].Value}");
            }

            return item;
        }

        public static Meta ParseMeta(XmlDocument doc)
        {
            var metaData = doc.DocumentElement?.SelectSingleNode("./region [@id='MetaData']/node [@id='MetaData']/children/node [@id='MetaData']");
            var saveTimeNode = metaData.SelectSingleNode("children/node [@id='SaveTime']");

            if (metaData == null)
            {
                throw new XmlException("Unable to find MeteData in meta savegame.");
            }

            var meta = new Meta
            {
                Level = metaData.SelectSingleNode("attribute [@id='Level']")?.Attributes[1].Value,
                Seed = metaData.SelectSingleNode("attribute [@id='Seed']")?.Attributes[1].Value,
                Difficulty = Int16.Parse(metaData.SelectSingleNode("attribute [@id='Difficulty']")?.Attributes[1].Value),
                SavegameType = Int16.Parse(metaData.SelectSingleNode("attribute [@id='SaveGameType']")?.Attributes[1].Value),
                Year = saveTimeNode.SelectSingleNode("attribute [@id='Year']")?.Attributes[1].Value,
                Month = saveTimeNode.SelectSingleNode("attribute [@id='Month']")?.Attributes[1].Value,
                Day = saveTimeNode.SelectSingleNode("attribute [@id='Day']")?.Attributes[1].Value,
                Hours = saveTimeNode.SelectSingleNode("attribute [@id='Hours']")?.Attributes[1].Value,
                Minutes = saveTimeNode.SelectSingleNode("attribute [@id='Minutes']")?.Attributes[1].Value,
                Seconds = saveTimeNode.SelectSingleNode("attribute [@id='Seconds']")?.Attributes[1].Value,
                Milliseconds = saveTimeNode.SelectSingleNode("attribute [@id='Milliseconds']")?.Attributes[1].Value
            };

            //Debug.WriteLine("TimeStamp: " + metaData.SelectSingleNode("attribute [@id='TimeStamp']")?.Attributes[1].Value);
            //Debug.WriteLine("Size: " + metaData.SelectSingleNode("attribute [@id='Size']")?.Attributes[1].Value);
            
            var gameVersionChildrenNodes = metaData.SelectNodes("children/node [@id='GameVersions']/children/node [@id='GameVersion']");
            foreach (XmlNode gameVersionNode in gameVersionChildrenNodes)
            {
                meta.GameVersions.Add(gameVersionNode.SelectSingleNode("attribute")?.Attributes[1].Value);
            }

            var modsChildrenNodes = metaData.SelectNodes("children/node [@id='ModuleSettings']/children/node [@id='Mods']/children/node [@id='ModuleShortDesc']");
            foreach (XmlNode moduleModNode in modsChildrenNodes)
            {
                meta.ModNames.Add(moduleModNode.SelectSingleNode("attribute [@id='Name']")?.Attributes[1].Value);
            }

            return meta;
        }
        #endregion

        #region write file
        public static XmlDocument WritePlayer(XmlDocument doc, Player[] players)
        {
            // find player data
            var playerData = doc.DocumentElement.SelectNodes("//*[@id='PlayerData']");

            if (playerData == null)
                throw new XmlException("Unable to find any player data in the savegame.");

            for (int i = 0; i < players.Length; i++)
            //Parallel.For(0, playerData.Count, parallelOptions, i =>
            {
                playerData[i].ParentNode.ParentNode.SelectSingleNode("attribute [@id='MaxVitalityPatchCheck']")
                    .Attributes[1].Value = players[i].MaxVitalityPatchCheck;
                playerData[i].ParentNode.ParentNode.SelectSingleNode("attribute [@id='Vitality']").Attributes[1].Value =
                    players[i].Vitality;
                playerData[i].ParentNode.ParentNode.SelectSingleNode("attribute [@id='Inventory']").Attributes[1].Value
                    = players[i].InventoryId;
                playerData[i].ParentNode.SelectSingleNode("node//attribute [@id='Experience']").Attributes[1].Value =
                    players[i].Experience;
                playerData[i].ParentNode.SelectSingleNode("node//attribute [@id='Reputation']").Attributes[1].Value =
                    players[i].Reputation;

                playerData[i].SelectSingleNode("children//attribute [@id='AttributePoints']").Attributes[1].Value =
                    players[i].AttributePoints;
                playerData[i].SelectSingleNode("children//attribute [@id='AbilityPoints']").Attributes[1].Value =
                    players[i].AbilityPoints;
                playerData[i].SelectSingleNode("children//attribute [@id='TalentPoints']").Attributes[1].Value =
                    players[i].TalentPoints;


                //var nodes = playerData[i].ParentNode.SelectNodes("node//node [@id='Skills']");
                //for (var j = 0; j < nodes?.Count; j++)
                //{
                //    Players[i].Skills.Add(nodes[j].FirstChild.Attributes[1].Value, skills[j].ChildNodes[1].Attributes[1].Value == "True");
                //}

                var nodes = playerData[i].SelectNodes("children//node [@id='Attributes']");
                for (var j = 0; j < nodes?.Count; j++)
                {
                    nodes[j].FirstChild.Attributes[1].Value = players[i].Attributes[j].ToString();
                }

                nodes = playerData[i].SelectNodes("children//node [@id='Abilities']");
                for (var j = 0; j < nodes?.Count; j++)
                {
                    nodes[j].FirstChild.Attributes[1].Value = players[i].Abilities[j].ToString();
                }

                nodes = playerData[i].SelectNodes("children//node [@id='Talents']");
                for (var j = 0; j < nodes?.Count; j++)
                {
                    nodes[j].FirstChild.Attributes[1].Value = players[i].Talents[j].ToString();
                }

                nodes = playerData[i].SelectNodes("children//node [@id='Traits']");
                for (var j = 0; j < nodes?.Count; j++)
                {
                    nodes[j].FirstChild.Attributes[1].Value = players[i].Traits[j].ToString();
                }

                // write item changes
                doc = WriteItemChanges(doc, players[i]);
                //});
            }
            return doc;
        }


        public static XmlDocument WriteItemChanges(XmlDocument doc, Player player)
        {
            if (player?.ItemChanges == null || player.ItemChanges.Count == 0)
                return doc;

            const string itemListXPath =
                "//region[@id='Items']/node[@id='Items']/children/node[@id='ItemFactory']/children/node[@id='Items']/children";

            // 1. Apply modifications to existing items first.
            var inventoryData = doc.DocumentElement.SelectNodes(
                $"//attribute [@id='Parent'] [@value='{player.InventoryId}']");
            var originalItemNodes = new List<XmlNode>();
            if (inventoryData != null)
            {
                foreach (XmlNode attributeNode in inventoryData)
                    originalItemNodes.Add(attributeNode.ParentNode);
            }

            foreach (var ic in player.ItemChanges)
            {
                if (ic.Value.ChangeType != ChangeType.Modify)
                    continue;

                var item = ic.Value.Item;
                if (item == null)
                    continue;

                try
                {
                    if (item.ItemXmlNodeIdx < 0 || item.ItemXmlNodeIdx >= originalItemNodes.Count)
                        continue;

                    var itemNode = originalItemNodes[item.ItemXmlNodeIdx];
                    if (!string.IsNullOrWhiteSpace(item.RawXml))
                    {
                        var rawDoc = new XmlDocument { PreserveWhitespace = true };
                        rawDoc.LoadXml(item.RawXml);
                        var imported = doc.ImportNode(rawDoc.DocumentElement, true);
                        itemNode.ParentNode.ReplaceChild(imported, itemNode);
                        originalItemNodes[item.ItemXmlNodeIdx] = imported;
                    }
                    else
                    {
                        ApplyLegacyModify(doc, itemNode, item);
                    }
                }
                catch (Exception ex)
                {
                    throw new ObjectNullException(ex, ic.Value);
                }
            }

            // 2. Insert copied items and template-added items.
            XmlNode targetChildren = doc.SelectSingleNode(itemListXPath);
            if (targetChildren == null)
                throw new XmlException("Unable to find the Items collection in the savegame.");

            // Insert after the last top-level item of this player, or append if the inventory is empty.
            XmlNode insertAfter = null;
            var playerItemNodes = targetChildren.SelectNodes(
                $"node[@id='Item' and attribute[@id='Parent' and @value='{player.InventoryId}']]");
            if (playerItemNodes != null && playerItemNodes.Count > 0)
                insertAfter = playerItemNodes[playerItemNodes.Count - 1];

            // Snapshot existing item nodes grouped by Parent for recursive container cloning.
            var itemsByParent = new Dictionary<string, List<XmlElement>>();
            var allItemNodes = targetChildren.SelectNodes("node[@id='Item']");
            if (allItemNodes != null)
            {
                foreach (XmlNode node in allItemNodes)
                {
                    if (!(node is XmlElement itemElement))
                        continue;
                    var parentValue = GetAttributeValue(itemElement, "Parent");
                    if (string.IsNullOrEmpty(parentValue))
                        continue;
                    if (!itemsByParent.TryGetValue(parentValue, out var list))
                    {
                        list = new List<XmlElement>();
                        itemsByParent[parentValue] = list;
                    }
                    list.Add(itemElement);
                }
            }

            // Fall back to the owner of an existing item if the character handle could not be parsed.
            string targetHandle = player.Handle;
            if (string.IsNullOrWhiteSpace(targetHandle) || targetHandle == "0")
            {
                targetHandle = null;
                if (playerItemNodes != null)
                {
                    foreach (XmlNode node in playerItemNodes)
                    {
                        var owner = GetAttributeValue(node, "owner");
                        if (!string.IsNullOrWhiteSpace(owner) && owner != "0")
                        {
                            targetHandle = owner;
                            break;
                        }
                    }
                }
            }

            long nextInventoryId = GetNextInventoryId(doc);

            foreach (var ic in player.ItemChanges)
            {
                var change = ic.Value;
                if (change.ChangeType == ChangeType.Copy)
                {
                    var copyItem = change.Item;
                    if (copyItem == null || string.IsNullOrWhiteSpace(copyItem.RawXml))
                        continue;

                    var rawDoc = new XmlDocument { PreserveWhitespace = true };
                    rawDoc.LoadXml(copyItem.RawXml);
                    var newRoot = (XmlElement)doc.ImportNode(rawDoc.DocumentElement, true);

                    Item.SetItemAttribute(doc, newRoot, "Parent", player.InventoryId, "5");
                    Item.SetItemAttribute(doc, newRoot, "Slot", copyItem.Slot, "3");
                    if (targetHandle != null)
                        Item.SetItemAttribute(doc, newRoot, "owner", targetHandle, "5");

                    var sourceInventory = GetAttributeValue(newRoot, "Inventory");
                    InsertItemNode(targetChildren, newRoot, ref insertAfter);

                    if (!string.IsNullOrEmpty(sourceInventory) && sourceInventory != "0")
                    {
                        var newInventoryId = nextInventoryId++;
                        Item.SetItemAttribute(doc, newRoot, "Inventory", newInventoryId.ToString(), "5");
                        RegisterInventoryCreator(doc, newInventoryId);
                        CloneContainerContents(
                            doc, targetChildren, itemsByParent,
                            sourceInventory, newInventoryId.ToString(),
                            targetHandle, ref insertAfter, ref nextInventoryId);
                    }
                }
                else if (change.ChangeType == ChangeType.Add)
                {
                    var template = change.ItemTemplate;
                    if (template == null)
                        continue;

                    string mapKey = template.TemplateKey;
                    string stats = template.Stats;
                    string empSlot = ic.Key;
                    string amount = template.Amount.ToString();
                    string owner = targetHandle ?? "0";
                    string rarityName = template.ItemRarity.ToString();
                    bool isEquipment = template.ItemSort == ItemSortType.Armor ||
                                       template.ItemSort == ItemSortType.Weapon;
                    string maxDurabilityAttribute = isEquipment
                        ? "<attribute id=\"MaxDurabilityPatchCheck\" value=\"100\" type=\"4\" />"
                        : "";
                    string statsNode = isEquipment
                        ? $@"<node id=""Stats"">
			                                        <attribute id=""IsIdentified"" value=""1"" type=""4"" />
			                                        <attribute id=""ItemType"" value=""{rarityName}"" type=""22"" />
			                                        <attribute id=""Durability"" value=""100"" type=""4"" />
			                                        <attribute id=""DurabilityCounter"" value=""8"" type=""4"" />
			                                        <attribute id=""RepairDurabilityPenalty"" value=""0"" type=""4"" />
			                                        <attribute id=""CustomRequirements"" value=""False"" type=""19"" />
			                                        <attribute id=""Level"" value=""1"" type=""4"" />
			                                        <attribute id=""Charges"" value=""0"" type=""4"" />
			                                        <children>
				                                        <node id=""PermanentBoost"">
					                                        <attribute id=""HasReflection"" value=""False"" type=""19"" />
					                                        <children><node id=""Abilities"" /></children>
				                                        </node>
			                                        </children>
		                                        </node>"
                        : "";

                    string rawXml = $@"<node id=""Item"">
	                                        <attribute id=""Translate"" value=""0 0 0"" type=""12"" />
	                                        <attribute id=""Flags"" value=""33240"" type=""5"" />
	                                        <attribute id=""Level"" value="""" type=""22"" />
	                                        <attribute id=""Rotate"" value="" 1.00  0.00  0.00 &#xD;&#xA; 0.00  1.00  0.00 &#xD;&#xA; 0.00  0.00  1.00 &#xD;&#xA;"" type=""15"" />
	                                        <attribute id=""Scale"" value=""1"" type=""6"" />
	                                        <attribute id=""Global"" value=""True"" type=""19"" />
	                                        <attribute id=""Velocity"" value=""0 0 0"" type=""12"" />
	                                        <attribute id=""GoldValueOverwrite"" value=""-1"" type=""4"" />
	                                        <attribute id=""UnsoldGenerated"" value=""False"" type=""19"" />
	                                        <attribute id=""IsKey"" value=""False"" type=""19"" />
	                                        <attribute id=""TreasureGenerated"" value=""False"" type=""19"" />
	                                        <attribute id=""CurrentTemplate"" value=""{mapKey}"" type=""22"" />
	                                        <attribute id=""CurrentTemplateType"" value=""0"" type=""1"" />
	                                        <attribute id=""OriginalTemplate"" value=""{mapKey}"" type=""22"" />
	                                        <attribute id=""OriginalTemplateType"" value=""0"" type=""1"" />
	                                        <attribute id=""Stats"" value=""{stats}"" type=""22"" />
	                                        <attribute id=""IsGenerated"" value=""False"" type=""19"" />
	                                        <attribute id=""Inventory"" value=""0"" type=""5"" />
	                                        <attribute id=""Parent"" value=""{player.InventoryId}"" type=""5"" />
	                                        <attribute id=""Slot"" value=""{empSlot}"" type=""3"" />
	                                        <attribute id=""Amount"" value=""{amount}"" type=""4"" />
	                                        <attribute id=""Key"" value="""" type=""22"" />
	                                        <attribute id=""LockLevel"" value=""1"" type=""4"" />
	                                        <attribute id=""SurfaceCheckTimer"" value=""0"" type=""6"" />
	                                        <attribute id=""Vitality"" value=""-1"" type=""4"" />
	                                        <attribute id=""LifeTime"" value=""0"" type=""6"" />
	                                        <attribute id=""owner"" value=""{owner}"" type=""5"" />
	                                        <attribute id=""ItemType"" value=""{rarityName}"" type=""22"" />
	                                        <attribute id=""MaxVitalityPatchCheck"" value=""-1"" type=""4"" />
	                                        {maxDurabilityAttribute}
	                                        <children>
		                                        <node id=""ItemMachine"" /><node id=""VariableManager"" />
		                                        <node id=""StatusManager"" />
		                                        {statsNode}
	                                        </children>
                                        </node>";

                    XmlDocument temp = new XmlDocument();
                    temp.LoadXml(rawXml);
                    XmlNode imported = doc.ImportNode(temp.DocumentElement, true);
                    InsertItemNode(targetChildren, imported, ref insertAfter);
                }
            }

            return doc;
        }

        private static string GetAttributeValue(XmlNode node, string id)
        {
            var attributeNode = node?.SelectSingleNode($"attribute[@id='{id}']");
            return (attributeNode as XmlElement)?.GetAttribute("value");
        }

        private static void InsertItemNode(XmlNode targetChildren, XmlNode node, ref XmlNode insertAfter)
        {
            if (insertAfter == null)
                targetChildren.AppendChild(node);
            else
                insertAfter.ParentNode.InsertAfter(node, insertAfter);
            insertAfter = node;
        }

        private static long GetNextInventoryId(XmlDocument doc)
        {
            long max = 0;
            var nodes = doc.SelectNodes(
                "//region[@id='Items']/node[@id='Items']//attribute[@id='Inventory' or @id='Parent']" +
                " | //region[@id='Inventories']/node[@id='Inventories']/children/node[@id='InventoryFactory']/children/node[@id='Creators']/children/node[@id='Creator']/attribute[@id='Object']");
            if (nodes != null)
            {
                foreach (XmlNode node in nodes)
                {
                    var value = (node as XmlElement)?.GetAttribute("value");
                    if (long.TryParse(value, out var parsed) && parsed > max)
                        max = parsed;
                }
            }
            return max + 1;
        }

        private static void RegisterInventoryCreator(XmlDocument doc, long inventoryId)
        {
            var creatorsChildren = doc.SelectSingleNode(
                "//region[@id='Inventories']/node[@id='Inventories']/children/node[@id='InventoryFactory']/children/node[@id='Creators']/children");
            if (creatorsChildren == null)
                return;

            var idString = inventoryId.ToString();
            if (creatorsChildren.SelectSingleNode(
                    $"node[@id='Creator' and attribute[@id='Object' and @value='{idString}']]") != null)
                return;

            var creator = doc.CreateElement("node");
            creator.SetAttribute("id", "Creator");
            var obj = doc.CreateElement("attribute");
            obj.SetAttribute("id", "Object");
            obj.SetAttribute("value", idString);
            obj.SetAttribute("type", "5");
            creator.AppendChild(obj);
            creatorsChildren.AppendChild(creator);
        }

        private static void CloneContainerContents(
            XmlDocument doc, XmlNode targetChildren,
            Dictionary<string, List<XmlElement>> itemsByParent,
            string sourceInventoryId, string newParentInventoryId,
            string targetHandle, ref XmlNode insertAfter, ref long nextInventoryId)
        {
            if (string.IsNullOrEmpty(sourceInventoryId) ||
                !itemsByParent.TryGetValue(sourceInventoryId, out var sourceChildren))
                return;

            foreach (var sourceChild in sourceChildren)
            {
                var clone = (XmlElement)doc.ImportNode(sourceChild, true);
                Item.SetItemAttribute(doc, clone, "Parent", newParentInventoryId, "5");
                if (targetHandle != null)
                    Item.SetItemAttribute(doc, clone, "owner", targetHandle, "5");
                InsertItemNode(targetChildren, clone, ref insertAfter);

                var childSourceInventory = GetAttributeValue(sourceChild, "Inventory");
                if (!string.IsNullOrEmpty(childSourceInventory) && childSourceInventory != "0")
                {
                    var childNewInventoryId = nextInventoryId++;
                    Item.SetItemAttribute(doc, clone, "Inventory", childNewInventoryId.ToString(), "5");
                    RegisterInventoryCreator(doc, childNewInventoryId);
                    CloneContainerContents(
                        doc, targetChildren, itemsByParent,
                        childSourceInventory, childNewInventoryId.ToString(),
                        targetHandle, ref insertAfter, ref nextInventoryId);
                }
            }
        }

        private static void ApplyLegacyModify(XmlDocument doc, XmlNode itemNode, Item item)
        {
            var allowedChanges = item.GetAllowedChangeType();
            if (allowedChanges.Contains(nameof(item.Amount)))
                itemNode.SelectSingleNode("attribute [@id='Amount']").Attributes[1].Value = item.Amount;

            if (allowedChanges.Contains(nameof(item.LockLevel)))
                itemNode.SelectSingleNode("attribute [@id='LockLevel']").Attributes[1].Value = item.LockLevel;

            if (allowedChanges.Contains(nameof(item.Vitality)))
            {
                itemNode.SelectSingleNode("attribute [@id='Vitality']").Attributes[1].Value = item.Vitality;
                itemNode.SelectSingleNode("attribute [@id='MaxVitalityPatchCheck']").Attributes[1].Value = item.MaxVitalityPatchCheck;
            }

            if (allowedChanges.Contains(nameof(item.ItemRarity)))
                itemNode.SelectSingleNode("attribute [@id='ItemType']").Attributes[1].Value = item.ItemRarity.ToString();

            if (allowedChanges.Contains(nameof(item.Generation)) && item.Generation != null)
            {
                var genNode = itemNode.SelectSingleNode("children/node [@id='Generation']");
                if (genNode == null)
                {
                    genNode = doc.CreateDocumentFragment();
                    var level = item.Stats == null ? "1" : item.Stats.Level;
                    genNode.InnerXml =
                        $"<node id=\"Generation\"><attribute id=\"Base\" value=\"{item.Generation.Base}\" type=\"22\" /><attribute id=\"ItemType\" value=\"{item.ItemType}\" type=\"22\" /><attribute id=\"Level\" value=\"{level}\" type=\"2\" /><attribute id=\"Random\" value=\"{item.Generation.Random}\" type=\"4\" /><children /></node>";
                    itemNode.SelectSingleNode("children").AppendChild(genNode);
                    genNode = itemNode.SelectSingleNode("children/node [@id='Generation']");
                }

                var childrenNode = genNode.SelectSingleNode("children");
                if (childrenNode == null)
                {
                    childrenNode = doc.CreateElement("children");
                    genNode.AppendChild(childrenNode);
                    childrenNode = genNode.SelectSingleNode("children");
                }

                childrenNode.RemoveAll();
                foreach (var boostName in item.Generation.Boosts)
                {
                    var boost = doc.CreateDocumentFragment();
                    boost.InnerXml =
                        $"<node id=\"Boost\"><attribute id=\"Object\" value=\"{boostName}\" type=\"22\" /></node>";
                    childrenNode.AppendChild(boost);
                }

                itemNode.SelectSingleNode("attribute [@id='IsGenerated']").Attributes[1].Value = "True";
            }

            var statsNode = itemNode.SelectSingleNode("children/node [@id='Stats']");
            if (!allowedChanges.Contains(nameof(item.Stats)) || statsNode == null || item.Stats == null)
                return;

            statsNode.SelectSingleNode("attribute [@id='Durability']").Attributes[1].Value = item.Stats.Durability;
            statsNode.SelectSingleNode("attribute [@id='DurabilityCounter']").Attributes[1].Value = item.Stats.DurabilityCounter;
            statsNode.SelectSingleNode("attribute [@id='RepairDurabilityPenalty']").Attributes[1].Value = item.Stats.RepairDurabilityPenalty;
            statsNode.SelectSingleNode("attribute [@id='Level']").Attributes[1].Value = item.Stats.Level;
            statsNode.SelectSingleNode("attribute [@id='ItemType']").Attributes[1].Value = item.ItemType;
            statsNode.SelectSingleNode("attribute [@id='IsIdentified']").Attributes[1].Value = "1";
        }

        #endregion
    }


}