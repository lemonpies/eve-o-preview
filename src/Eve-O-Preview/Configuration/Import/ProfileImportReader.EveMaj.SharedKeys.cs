using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// The cycle groups of an EVE-Maj Preview profile. There a key may belong to several hotkey groups, or to several characters, and then goes
	// through all of them as one list, in the file's order. In EVE-O a key belongs to one cycle group or one client, so the holders of a shared
	// key become one cycle group; a group's keys that no other group has stay with a cycle group of its own
	public static partial class ProfileImportReader
	{
		private sealed partial class EveMajConversion
		{
			// The characters that have a hotkey, in the file's order
			private readonly List<KeyHolder> _characterKeys = new List<KeyHolder>();

			// What becomes a cycle group each, in the profile's order
			private readonly List<KeyChain> _cycleChains = new List<KeyChain>();

			// A hotkey group, or a character with its own hotkeys (Forward only). A key is a pair: as the file has it, and as EVE-O writes it
			private sealed class KeyHolder
			{
				internal KeyHolder(string name, string path)
				{
					this.Name = name;
					this.Path = path;
				}

				internal string Name { get; }
				internal string Path { get; }
				internal List<string> Titles { get; } = new List<string>();
				internal bool HasLoginScreens { get; set; }
				internal List<KeyValuePair<string, string>> Forward { get; } = new List<KeyValuePair<string, string>>();
				internal List<KeyValuePair<string, string>> Backward { get; } = new List<KeyValuePair<string, string>>();
			}

			// The keys that exactly these holders have, all in the same direction
			private sealed class KeyChain
			{
				internal KeyChain(List<KeyHolder> holders)
				{
					this.Holders = holders;
				}

				internal List<KeyHolder> Holders { get; }
				internal List<string> Forward { get; } = new List<string>();
				internal List<string> Backward { get; } = new List<string>();
			}

			// The holders' keys by who has them. A holder without any key is a chain of its own
			private static List<KeyChain> ChainsOf(List<KeyHolder> holders)
			{
				Dictionary<string, List<int>> forward = EveMajConversion.SharersOf(holders, holder => holder.Forward);
				Dictionary<string, List<int>> backward = EveMajConversion.SharersOf(holders, holder => holder.Backward);
				List<KeyChain> chains = new List<KeyChain>();
				Dictionary<string, KeyChain> bySharers = new Dictionary<string, KeyChain>(StringComparer.Ordinal);
				KeyChain ChainOf(List<int> sharers)
				{
					string id = string.Join(",", sharers);
					if (!bySharers.TryGetValue(id, out KeyChain chain))
					{
						bySharers[id] = chain = new KeyChain(sharers.Select(index => holders[index]).ToList());
						chains.Add(chain);
					}

					return chain;
				}

				for (int i = 0; i < holders.Count; i++)
				{
					// Each key once, at the first holder that has it
					foreach (string key in holders[i].Forward.Select(pair => pair.Value).Where(key => forward[key][0] == i))
					{
						ChainOf(forward[key]).Forward.Add(key);
					}

					foreach (string key in holders[i].Backward.Select(pair => pair.Value).Where(key => backward[key][0] == i))
					{
						ChainOf(backward[key]).Backward.Add(key);
					}

					if (holders[i].Forward.Count + holders[i].Backward.Count == 0)
					{
						ChainOf(new List<int> { i });
					}
				}

				return chains;
			}

			// Each key with the places of the holders that have it, in their order
			private static Dictionary<string, List<int>> SharersOf(List<KeyHolder> holders, Func<KeyHolder, List<KeyValuePair<string, string>>> keysOf)
			{
				Dictionary<string, List<int>> sharers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
				for (int i = 0; i < holders.Count; i++)
				{
					foreach (KeyValuePair<string, string> pair in keysOf(holders[i]))
					{
						if (!sharers.TryGetValue(pair.Value, out List<int> places))
						{
							sharers[pair.Value] = places = new List<int>();
						}

						places.Add(i);
					}
				}

				return sharers;
			}

			private void WriteCycleGroups()
			{
				if (this._cycleChains.Count == 0)
				{
					return;
				}

				// A group of the file's own keeps its name; one put together is named after its holders, and never as another group
				HashSet<string> taken = new HashSet<string>(this._cycleChains.Where(chain => chain.Holders.Count == 1).Select(chain => chain.Holders[0].Name), StringComparer.OrdinalIgnoreCase);
				List<CycleGroupConfiguration> groups = new List<CycleGroupConfiguration>();
				foreach (KeyChain chain in this._cycleChains)
				{
					string name = chain.Holders[0].Name;
					if (chain.Holders.Count > 1)
					{
						name = ProfileImportSections.UniqueName(string.Join(", ", chain.Holders.Select(holder => holder.Name).Distinct(StringComparer.Ordinal)), taken.Contains);
						taken.Add(name);
					}

					CycleGroupConfiguration group = new CycleGroupConfiguration { Name = name, ForwardHotkeys = chain.Forward, BackwardHotkeys = chain.Backward };
					foreach (string title in chain.Holders.SelectMany(holder => holder.Titles))
					{
						group.ClientsOrder.TryAdd(title, group.ClientsOrder.Count + 1);
					}

					// The login screens come after every character, once, when any of the holders has them
					if (chain.Holders.Any(holder => holder.HasLoginScreens))
					{
						group.ClientsOrder.Add(WindowIdentity.LoginTitle, group.ClientsOrder.Count + 1);
					}

					groups.Add(group);
					this._changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Changed,
						string.Join(", ", chain.Holders.Select(holder => holder.Path)), $"{EveMajConversion.Text(group.ClientsOrder.Count)} clients", "converted", "converted to CycleGroup"));
				}

				this._eveo["CycleGroups"] = JArray.FromObject(groups);
			}
		}
	}
}
