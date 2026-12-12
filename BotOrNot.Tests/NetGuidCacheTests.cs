using Unreal.Core.Models;

namespace BotOrNot.Tests;

/// <summary>
/// Export groups are often exported after the first bunch of the object that uses them. The
/// Infinite player-state component is one: its group only appears once a player becomes an
/// Infinite, long after every player state has replicated the (still empty) component.
/// </summary>
[TestFixture]
public sealed class NetGuidCacheTests
{
    private const string InfiniteGroupPath = "/BrightCalm/Components/BP_PSC_BrightCalm.BP_PSC_BrightCalm_C";

    [Test]
    public void UnresolvedPath_IsRetriedOnceNewExportGroupsAreKnown()
    {
        var cache = new NetGuidCache();
        cache.AddToExportGroupMap("/Script/FortniteGame.FortPlayerStateAthena", Group("/Script/FortniteGame.FortPlayerStateAthena", 1));
        cache.NetGuidToPathName[500] = "BP_PSC_BrightCalm_C";

        Assert.That(cache.GetNetFieldExportGroup(500u), Is.Null, "The group has not been exported yet.");
        Assert.That(cache.GetNetFieldExportGroup(500u), Is.Null, "A repeated miss stays a miss.");

        var infiniteGroup = Group(InfiniteGroupPath, 2);
        cache.AddToExportGroupMap(InfiniteGroupPath, infiniteGroup);

        Assert.That(cache.GetNetFieldExportGroup(500u), Is.SameAs(infiniteGroup),
            "A path that failed earlier must resolve once its export group arrives.");
    }

    [Test]
    public void UnrelatedNewExportGroup_DoesNotResolveAFailedPath()
    {
        var cache = new NetGuidCache();
        cache.NetGuidToPathName[500] = "BP_PSC_BrightCalm_C";

        Assert.That(cache.GetNetFieldExportGroup(500u), Is.Null);
        cache.AddToExportGroupMap("/Script/FortniteGame.FortRegenHealthSet", Group("/Script/FortniteGame.FortRegenHealthSet", 1));

        Assert.That(cache.GetNetFieldExportGroup(500u), Is.Null);
    }

    private static NetFieldExportGroup Group(string path, uint index) => new()
    {
        PathName = path,
        PathNameIndex = index,
        NetFieldExportsLength = 0,
        NetFieldExports = []
    };
}
