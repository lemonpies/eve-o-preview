using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.Intel
{
	// What a region lookup came to: the region's name, or the answer that stopped it (no answer, an error, a wait), or none of either
	// when ESI knows no such system
	public sealed class DotlanRegionAnswer
	{
		public DotlanRegionAnswer(string region, IntelAnswer failure)
		{
			this.Region = region;
			this.Failure = failure;
		}

		public string Region { get; }

		public IntelAnswer Failure { get; }
	}

	// The region of a system, for the Dotlan button's map pages: the system's name to its id (POST /universe/ids/, its systems bucket),
	// the system to its constellation, the constellation to its region, the region to its name: four requests the first time a system is
	// asked for, and none after, as the names are kept for as long as EVE-O runs. A lookup that fails keeps nothing, so the next press
	// asks again. Not thread-safe: the UI thread presses
	public sealed class DotlanRegions
	{
		private readonly IntelHttpClient _http;
		private readonly Dictionary<string, string> _regions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public DotlanRegions(IntelHttpClient http)
		{
			this._http = http;
		}

		public bool TryKnown(string system, out string region)
		{
			return this._regions.TryGetValue(system, out region);
		}

		public async Task<DotlanRegionAnswer> Look(string system)
		{
			if (this.TryKnown(system, out string known))
			{
				return new DotlanRegionAnswer(known, null);
			}

			IntelAnswer ids = await this._http.ResolveSystemId(system);
			if (!DotlanRegions.Answered(ids))
			{
				return new DotlanRegionAnswer(null, ids);
			}

			long? systemId = IntelSites.ReadSystemId(ids.Body, system);
			if (systemId == null)
			{
				return new DotlanRegionAnswer(null, null);
			}

			IntelAnswer systemAnswer = await this._http.GetSystem(systemId.Value);
			if (!DotlanRegions.Answered(systemAnswer))
			{
				return new DotlanRegionAnswer(null, systemAnswer);
			}

			long? constellationId = IntelSites.ReadIdField(systemAnswer.Body, "constellation_id");
			if (constellationId == null)
			{
				return new DotlanRegionAnswer(null, null);
			}

			IntelAnswer constellation = await this._http.GetConstellation(constellationId.Value);
			if (!DotlanRegions.Answered(constellation))
			{
				return new DotlanRegionAnswer(null, constellation);
			}

			long? regionId = IntelSites.ReadIdField(constellation.Body, "region_id");
			if (regionId == null)
			{
				return new DotlanRegionAnswer(null, null);
			}

			IntelAnswer regionAnswer = await this._http.GetRegion(regionId.Value);
			if (!DotlanRegions.Answered(regionAnswer))
			{
				return new DotlanRegionAnswer(null, regionAnswer);
			}

			// Only a name Dotlan can carry is kept: anything else is no region
			string region = IntelSites.ReadText(regionAnswer.Body, "name");
			if (!DotlanTargets.IsName(region))
			{
				return new DotlanRegionAnswer(null, null);
			}

			this._regions[system] = region;
			return new DotlanRegionAnswer(region, null);
		}

		// A 2xx with its body: ESI answers these with no redirect, and none is followed
		private static bool Answered(IntelAnswer answer)
		{
			return (answer.Status >= 200) && (answer.Status < 300) && (answer.Body != null);
		}
	}
}
