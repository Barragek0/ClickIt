using ZLinq;
using ClickIt.Shared.Game;

namespace ClickIt.Tests.Features.Labels.Selection;

// These are managed snapshots of the iteration shapes, not ExileAPI memory reads.
[TestClass]
[DoNotParallelize]
public class LinqHotPathBenchmarksTests
{
    private const int InputCount = 50_000;
    private const int LabelLimit = 1_000;
    private const int Samples = 21;
    private const int OperationsPerSample = 8;

    public TestContext TestContext { get; set; } = null!;

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public void StrongboxMetadataProjection_ImplementationsPreserveOrder(bool stress)
    {
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in ClickItSettings.StrongboxTableEntries)
            ids.Add(entry.Id);
        if (stress)
            for (int i = ids.Count; i < InputCount; i++)
                ids.Add($"unknown-{i}");

        string[] Loop()
        {
            HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
            foreach (string id in ids)
            {
                var entry = global::ClickIt.Core.Settings.Defaults.SettingsDefaultsService.TryGetStrongboxFilterById(id);
                if (entry == null || (HostGame.IsPoE2 && !entry.IsAvailable(isPoE2: true)))
                    continue;
                foreach (string identifier in entry.GetMetadataIdentifiers(HostGame.IsPoE2))
                    if (!string.IsNullOrWhiteSpace(identifier))
                        result.Add(identifier);
            }
            return [.. result];
        }
        string[] Linq() => ids.Select(global::ClickIt.Core.Settings.Defaults.SettingsDefaultsService.TryGetStrongboxFilterById)
            .Where(static entry => entry != null && (!HostGame.IsPoE2 || entry.IsAvailable(isPoE2: true)))
            .SelectMany(static entry => entry!.GetMetadataIdentifiers(HostGame.IsPoE2))
            .Where(static identifier => !string.IsNullOrWhiteSpace(identifier))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var method = typeof(ClickItSettings).GetMethod("BuildStrongboxMetadataIdentifiers", BindingFlags.Static | BindingFlags.NonPublic)!;
        var actual = method.CreateDelegate<Func<HashSet<string>, string[]>>();

        string[] expected = Loop();
        Linq().Should().Equal(expected);
        actual(ids).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"strongbox metadata ids={ids.Count}", Loop, Linq, () => actual(ids),
                warmup: stress ? 2 : 100, operationsPerSample: stress ? 1 : 1000);
    }

    [DataTestMethod]
    [DataRow(8)]
    [DataRow(12_500)]
    [TestCategory("Regression")]
    public void AltarSignature_ImplementationsPreserveSectionOrder(int sectionCount)
    {
        string[] first = Enumerable.Range(0, sectionCount).Select(static i => $"top-up-{i}").ToArray();
        string[] second = Enumerable.Range(0, sectionCount).Select(static i => $"top-down-{i}").ToArray();
        string[] third = Enumerable.Range(0, sectionCount).Select(static i => $"bottom-up-{i}").ToArray();
        string[] fourth = Enumerable.Range(0, sectionCount).Select(static i => $"bottom-down-{i}").ToArray();

        string Loop()
        {
            List<string> items = new(sectionCount * 4);
            foreach (string[] section in new[] { first, second, third, fourth })
                for (int i = 0; i < section.Length; i++)
                    items.Add(section[i]);
            return string.Join("|", items);
        }
        string Linq() => string.Join("|", first.Concat(second).Concat(third).Concat(fourth));
        string ZLinq() => string.Join("|", first.AsValueEnumerable().Concat(second.AsValueEnumerable())
            .Concat(third.AsValueEnumerable()).Concat(fourth.AsValueEnumerable()).ToArray());

        string expected = Loop();
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"altar signature entries={sectionCount * 4}", Loop, Linq, ZLinq,
                warmup: sectionCount == 8 ? 100 : 2, operationsPerSample: sectionCount == 8 ? 1000 : 1);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void BlightRealSegmentCount_ImplementationsAgree(int count)
    {
        LaneCoverageResult[] coverage = new LaneCoverageResult[count];
        for (int i = 0; i < count; i++)
            coverage[i] = new LaneCoverageResult(i % 2 == 0 ? 0 : -1, false, default);

        int Loop()
        {
            int real = 0;
            for (int i = 0; i < coverage.Length; i++)
                if (BlightLaneTopology.IsRealLaneSegment(coverage[i]))
                    real++;
            return real;
        }

        int Linq() => coverage.Count(BlightLaneTopology.IsRealLaneSegment);
        int ZLinq() => coverage.AsValueEnumerable().Count(BlightLaneTopology.IsRealLaneSegment);

        int expected = (count + 1) / 2;
        Loop().Should().Be(expected);
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"blight real segments count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void DelveGoalLinkCount_ImplementationsAgree(int count)
    {
        long[] links = new long[count];
        Dictionary<long, int> cells = [];
        for (int i = 0; i < count; i++)
        {
            links[i] = i;
            if ((i & 1) == 0)
                cells[i] = i;
        }

        int Loop()
        {
            int present = 0;
            foreach (long link in links)
                if (cells.ContainsKey(link))
                    present++;
            return present;
        }

        int Linq() => links.Count(cells.ContainsKey);
        int ZLinq() => links.AsValueEnumerable().Count(cells.ContainsKey);

        int expected = (count + 1) / 2;
        Loop().Should().Be(expected);
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"delve goal link count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(3, 1)]
    [DataRow(3, -1)]
    [DataRow(InputCount, InputCount / 2)]
    [TestCategory("Regression")]
    public void BlightParentFilter_ImplementationsPreserveOrder(int count, int excluded)
    {
        List<int> parents = new(count);
        for (int i = 0; i < count; i++)
            parents.Add(i);

        int[] Loop()
        {
            List<int> result = [];
            for (int i = 0; i < parents.Count; i++)
                if (parents[i] != excluded)
                    result.Add(parents[i]);
            return result.ToArray();
        }

        int[] Linq() => parents.Where(parent => parent != excluded).ToArray();
        int[] ZLinq() => parents.AsValueEnumerable().Where(parent => parent != excluded).ToArray();

        int[] expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"blight parent filter count={count} excluded={excluded}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [TestCategory("Regression")]
    public void SettingsRowVisibility_ImplementationsMatchCatalogs(bool isPoE2, bool matchLast)
    {
        var settings = new ClickItSettings();
        settings.ClickItems.Value = false;
        settings.ItemTypeWhitelistIds.Clear();
        settings.ItemTypeWhitelistSubtypeIds.Clear();
        settings.ItemTypeBlacklistSubtypeIds.Clear();
        settings.StrongboxClickIds.Clear();
        if (matchLast)
        {
            settings.ItemTypeWhitelistIds.Add(ItemCategoryCatalog.All.Last(category => category.IsAvailable(isPoE2)).Id);
            settings.StrongboxClickIds.Add(ClickItSettings.StrongboxTableEntries.Last(entry => entry.IsAvailable(isPoE2)).Id);
        }

        bool ItemLoop()
        {
            foreach (var category in ItemCategoryCatalog.All)
                if (category.IsAvailable(isPoE2) && settings.ItemTypeWhitelistIds.Contains(category.Id))
                    return true;
            return false;
        }
        bool ItemLinq() => ItemCategoryCatalog.All.Any(category => category.IsAvailable(isPoE2) && settings.ItemTypeWhitelistIds.Contains(category.Id));
        bool ItemZLinq() => ItemCategoryCatalog.All.AsValueEnumerable().Any(category => category.IsAvailable(isPoE2) && settings.ItemTypeWhitelistIds.Contains(category.Id));
        bool StrongboxLoop()
        {
            foreach (var entry in ClickItSettings.StrongboxTableEntries)
                if (entry.IsAvailable(isPoE2) && settings.StrongboxClickIds.Contains(entry.Id))
                    return true;
            return false;
        }
        bool StrongboxLinq() => ClickItSettings.StrongboxTableEntries.Any(entry => entry.IsAvailable(isPoE2) && settings.StrongboxClickIds.Contains(entry.Id));
        bool StrongboxZLinq() => ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Any(entry => entry.IsAvailable(isPoE2) && settings.StrongboxClickIds.Contains(entry.Id));

        ItemLoop().Should().Be(matchLast);
        ItemLinq().Should().Be(matchLast);
        ItemZLinq().Should().Be(matchLast);
        MechanicSettingsVisibility.ShouldRenderItemsRow(settings, false, "", isPoE2).Should().Be(matchLast);
        StrongboxLoop().Should().Be(matchLast);
        StrongboxLinq().Should().Be(matchLast);
        StrongboxZLinq().Should().Be(matchLast);
        MechanicSettingsVisibility.ShouldRenderStrongboxesRow(settings, false, "", isPoE2).Should().Be(matchLast);
        if (BenchmarksEnabled())
        {
            Measure($"item row isPoE2={isPoE2} matchLast={matchLast}", ItemLoop, ItemLinq, ItemZLinq, operationsPerSample: 5000);
            Measure($"strongbox row isPoE2={isPoE2} matchLast={matchLast}", StrongboxLoop, StrongboxLinq, StrongboxZLinq, operationsPerSample: 5000);
        }
    }

    [DataTestMethod]
    [DataRow(3, false)]
    [DataRow(3, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void SkillChordValidation_ImplementationsDetectEmptyComponents(int count, bool emptyLast)
    {
        string[] parts = new string[count];
        Array.Fill(parts, "CTRL");
        if (emptyLast)
            parts[^1] = string.Empty;
        bool Loop()
        {
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0)
                    return true;
            return false;
        }
        bool Linq() => parts.Any(static part => part.Length == 0);
        bool ZLinq() => parts.AsValueEnumerable().Any(static part => part.Length == 0);

        Loop().Should().Be(emptyLast);
        Linq().Should().Be(emptyLast);
        ZLinq().Should().Be(emptyLast);
        if (BenchmarksEnabled())
            Measure($"skill chord validation count={count} emptyLast={emptyLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(3, false)]
    [DataRow(3, true)]
    [DataRow(12, false)]
    [DataRow(12, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void DelveEncounterNames_ImplementationsPreserveCaseSensitiveMembership(int count, bool matchLast)
    {
        string[] names = new string[count];
        Array.Fill(names, "other");
        if (matchLast)
            names[^1] = "Primeval Chamber";
        string target = "Primeval Chamber";
        bool Loop()
        {
            for (int i = 0; i < names.Length; i++)
                if (names[i] == target)
                    return true;
            return false;
        }
        bool Linq() => names.Contains(target);
        bool ZLinq() => names.AsValueEnumerable().Contains(target);

        Loop().Should().Be(matchLast);
        Linq().Should().Be(matchLast);
        ZLinq().Should().Be(matchLast);
        names.AsValueEnumerable().Contains("primeval chamber").Should().BeFalse();
        if (BenchmarksEnabled())
            Measure($"delve encounter membership count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void ClickPointBlockers_ImplementationsPreserveInclusiveBoundary(int count, bool matchLast)
    {
        List<RectangleF> rectangles = new(count);
        for (int i = 0; i < count; i++)
            rectangles.Add(new RectangleF(500, 500, 10, 10));
        if (matchLast)
            rectangles[^1] = new RectangleF(10, 20, 10, 10);
        Vector2 point = new(20, 30);
        bool Loop() => LabelClickPointSearch.IsPointBlocked(point, rectangles);
        bool Linq() => rectangles.Any(rect => LabelClickPointSearch.IsPointInsideRect(point, rect));
        bool ZLinq() => rectangles.AsValueEnumerable().Any(rect => LabelClickPointSearch.IsPointInsideRect(point, rect));

        Loop().Should().Be(matchLast);
        Linq().Should().Be(matchLast);
        ZLinq().Should().Be(matchLast);
        if (BenchmarksEnabled())
            Measure($"click point blockers count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void BlightControlGroups_ImplementationsPreserveGroupAndStepOrder(int count)
    {
        List<BlightPlanStep> steps = new(count);
        for (int i = 0; i < count; i++)
            steps.Add(new BlightPlanStep(i % 2 == 0 ? BlightPlanAction.Build : BlightPlanAction.Upgrade,
                new NumVector2(i % 128, i % 7), i % 5 == 0 ? BlightTowerType.Fireball : BlightTowerType.Chilling, i % 4 + 1));
        BlightTowerType damageType = BlightTowerType.Fireball;
        List<BlightPlanStep> Loop()
        {
            Dictionary<NumVector2, List<BlightPlanStep>> groups = [];
            foreach (BlightPlanStep step in steps)
            {
                if (step.TowerType == damageType)
                    continue;
                if (!groups.TryGetValue(step.FoundationPosition, out List<BlightPlanStep>? group))
                    groups[step.FoundationPosition] = group = [];
                group.Add(step);
            }
            List<BlightPlanStep> result = [];
            foreach (List<BlightPlanStep> group in groups.Values)
                result.AddRange(group);
            return result;
        }
        List<BlightPlanStep> Linq()
        {
            var groups = steps.Where(step => step.TowerType != damageType).ToLookup(static step => step.FoundationPosition);
            List<BlightPlanStep> result = [];
            foreach (var group in groups)
                result.AddRange(group);
            return result;
        }
        List<BlightPlanStep> ZLinq()
        {
            var groups = steps.AsValueEnumerable().Where(step => step.TowerType != damageType).ToLookup(static step => step.FoundationPosition);
            List<BlightPlanStep> result = [];
            foreach (var group in groups)
                result.AddRange(group);
            return result;
        }

        List<BlightPlanStep> expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"blight control groups count={count}", () => Loop().Count, () => Linq().Count, () => ZLinq().Count,
                warmup: count == InputCount ? 3 : 100, operationsPerSample: count == InputCount ? 2 : 1000);
    }

    [DataTestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void ExpiredCurrencySnapshot_ImplementationsPreserveSelectedKeyOrder(int count, bool mixed)
    {
        Dictionary<long, long> entries = new(count);
        for (int i = 0; i < count; i++)
            entries.Add(i, mixed && i % 2 == 0 ? 750 : 751);
        long now = 1000;
        int retryMs = 250;
        long[] Loop()
        {
            List<long> expired = [];
            foreach (KeyValuePair<long, long> entry in entries)
                if (now - entry.Value >= retryMs)
                    expired.Add(entry.Key);
            return [.. expired];
        }
        long[] Linq() => entries.Where(pair => now - pair.Value >= retryMs).Select(static pair => pair.Key).ToArray();
        long[] ZLinq() => entries.AsValueEnumerable().Where(pair => now - pair.Value >= retryMs).Select(static pair => pair.Key).ToArray();

        long[] expected = Loop();
        expected.Length.Should().Be(mixed ? (count + 1) / 2 : 0);
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"currency expiry count={count} mixed={mixed}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 4 : 5000);
    }

    [DataTestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void InventoryReaderLookup_ImplementationsPreserveFirstMatch(int count, bool matchLast)
    {
        IInventoryIntMemberReadStrategy[] strategies = new IInventoryIntMemberReadStrategy[count];
        for (int i = 0; i < count; i++)
            strategies[i] = new InventoryIntMemberReadStrategy(i == count - 1 && matchLast ? "target" : "other", static _ => (true, 1));
        string memberName = "target";
        IInventoryIntMemberReadStrategy? Loop()
        {
            for (int i = 0; i < strategies.Length; i++)
                if (strategies[i].Name.Equals(memberName, StringComparison.Ordinal))
                    return strategies[i];
            return null;
        }
        IInventoryIntMemberReadStrategy? Linq() => strategies.FirstOrDefault(strategy => strategy.Name.Equals(memberName, StringComparison.Ordinal));
        IInventoryIntMemberReadStrategy? ZLinq() => strategies.AsValueEnumerable().FirstOrDefault(strategy => strategy.Name.Equals(memberName, StringComparison.Ordinal));

        IInventoryIntMemberReadStrategy? expected = Loop();
        (expected != null).Should().Be(matchLast);
        Linq().Should().BeSameAs(expected);
        ZLinq().Should().BeSameAs(expected);
        if (BenchmarksEnabled())
            Measure($"inventory reader lookup count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 2 : 5000);
    }

    [DataTestMethod]
    [DataRow(20)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void TieredModifierSet_ImplementationsPreserveInsertionOrder(int count)
    {
        UltimatumModifierGroupEntry[] groups = Enumerable.Range(0, count)
            .Select(index => new UltimatumModifierGroupEntry($"group-{index % 20}", "name", ["shared", $"tier-{index % 10}"]))
            .ToArray();
        HashSet<string> Loop()
        {
            HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
            foreach (UltimatumModifierGroupEntry group in groups)
            {
                result.Add(group.Id);
                foreach (string member in group.Members)
                    result.Add(member);
            }
            return result;
        }
        HashSet<string> Linq() => groups.SelectMany(static group => group.Members.Prepend(group.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> ZLinq() => groups.AsValueEnumerable()
            .SelectMany(static group => group.Members.AsValueEnumerable().Prepend(group.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        HashSet<string> expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"tiered modifier set count={count}", Loop, Linq, ZLinq,
                warmup: count == InputCount ? 3 : 100, operationsPerSample: count == InputCount ? 2 : 1000);
    }

    [DataTestMethod]
    [DataRow(9)]
    [DataRow(64)]
    [TestCategory("Regression")]
    public void TimingBufferConstruction_ProducesIndependentBuffers(int count)
    {
        global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer[] Loop()
        {
            var buffers = new global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer[count];
            for (int i = 0; i < buffers.Length; i++)
                buffers[i] = new(expiryMs: 10_000, maxSamples: 60);
            return buffers;
        }
        global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer[] Linq()
            => Enumerable.Range(0, count).Select(static _ => new global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer(expiryMs: 10_000, maxSamples: 60)).ToArray();
        global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer[] ZLinq()
            => ValueEnumerable.Range(0, count).Select(static _ => new global::ClickIt.Features.Observability.Performance.ExpiringSampleBuffer(expiryMs: 10_000, maxSamples: 60)).ToArray();

        foreach (var buffers in new[] { Loop(), Linq(), ZLinq() })
        {
            buffers.Should().HaveCount(count);
            buffers[0].Record(1);
            buffers[0].Stats.SampleCount.Should().Be(1);
            buffers[1].Stats.SampleCount.Should().Be(0);
        }
        if (BenchmarksEnabled())
            Measure($"timing buffer construction count={count}", Loop, Linq, ZLinq, warmup: 10, operationsPerSample: 100);
    }

    [DataTestMethod]
    [DataRow("Items/Currency/Orb")]
    [DataRow("Metadata/Items/Currency/Orb")]
    [DataRow("Metadata/Items/Weapons/Sword")]
    [DataRow("OtherItems/Currency/Orb/Items/Currency/Orb")]
    [TestCategory("Regression")]
    public void PoE2ItemMetadataMatcher_PreservesPriorSegmentMatching(string path)
    {
        if (!HostGame.IsPoE2)
            return;

        string identifier = "Items/Currency/Orb";
        string[] rules = [identifier];
        bool Original()
            => identifier.Length != 0
                && !identifier.StartsWith("all:", StringComparison.OrdinalIgnoreCase)
                && !identifier.StartsWith("name:", StringComparison.OrdinalIgnoreCase)
                && identifier.StartsWith("Items/", StringComparison.OrdinalIgnoreCase)
                && (path.StartsWith(identifier, StringComparison.OrdinalIgnoreCase)
                    || path.Contains("/" + identifier, StringComparison.OrdinalIgnoreCase));
        bool Current() => MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, identifier);
        bool ValueQuery() => rules.AsValueEnumerable().Any(rule => MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, rule));

        Current().Should().Be(Original());
        ValueQuery().Should().Be(Original());
        if (BenchmarksEnabled())
            Measure($"poe2 item metadata {path}", Original, Current, ValueQuery,
                operationsPerSample: 5000, labels: ["original", "current", "current+ZLinq"]);
    }

    [DataTestMethod]
    [DataRow(6)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void SubgroupNames_ImplementationsPreserveFirstCasingAndOrder(int count)
    {
        string?[] names = ["Act 3", "act 2", "ACT 3", " ", null, "Act 5"];
        ToggleNode node = new(true);
        List<MechanicToggleTableEntry> input = Enumerable.Range(0, count)
            .Select(index => new MechanicToggleTableEntry("id", "name", node, Subgroup: names[index % names.Length])).ToList();
        string[] Loop()
        {
            List<string> result = [];
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < input.Count; index++)
            {
                string? name = input[index].Subgroup;
                if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                    result.Add(name);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return [.. result];
        }
        string[] Linq() => input.Select(static entry => entry.Subgroup).Where(static name => !string.IsNullOrWhiteSpace(name))
            .Select(static name => name!).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        string[] ZLinq() => input.AsValueEnumerable().Select(static entry => entry.Subgroup).Where(static name => !string.IsNullOrWhiteSpace(name))
            .Select(static name => name!).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        string[] expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"subgroup names count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 4 : 5000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AlternativeProjection_StopsBeforeExpandingLaterValues()
    {
        List<string> expanded = [];
        IEnumerable<string> Expand(string value)
        {
            expanded.Add(value);
            yield return value;
            throw new InvalidOperationException("Later variants must not be read after the first match.");
        }

        string[] alternatives = ["first", "second"];
        string result = alternatives.AsValueEnumerable().SelectMany(Expand)
            .Select(static value => value.ToUpperInvariant())
            .Where(static value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .First();

        result.Should().Be("FIRST");
        expanded.Should().Equal("first");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MultiKeyOrdering_HasDifferentSelectorEvaluationOrderFromSystemLinq()
    {
        int[] values = [3, 1, 2, 0];
        List<string> originalReads = [];
        List<string> convertedReads = [];
        int Key(int value, string level, List<string> reads)
        {
            reads.Add($"{level}:{value}");
            return level == "first" ? value % 2 : value;
        }

        int[] expected = values.OrderBy(value => Key(value, "first", originalReads))
            .ThenBy(value => Key(value, "second", originalReads)).ToArray();
        int[] actual = values.AsValueEnumerable().OrderBy(value => Key(value, "first", convertedReads))
            .ThenBy(value => Key(value, "second", convertedReads)).ToArray();

        actual.Should().Equal(expected);
        originalReads.Should().Equal("first:3", "first:1", "first:2", "first:0", "second:3", "second:1", "second:2", "second:0");
        convertedReads.Should().Equal("second:3", "second:1", "second:2", "second:0", "first:3", "first:1", "first:2", "first:0");
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(100)]
    [DataRow(10_000)]
    [TestCategory("Regression")]
    public void ExpiringSampleSnapshot_ImplementationsPreserveQueueOrder(int count)
    {
        Queue<(long TimestampMs, double Value)> samples = new();
        for (int i = 0; i < count; i++)
            samples.Enqueue((i, i % 3 == 0 ? -i : i));

        double[] Loop()
        {
            double[] values = new double[samples.Count];
            int i = 0;
            foreach ((_, double value) in samples)
                values[i++] = value;
            return values;
        }
        double[] Linq() => samples.Select(static sample => sample.Value).ToArray();
        double[] ZLinq() => samples.AsValueEnumerable().Select(static sample => sample.Value).ToArray();

        double[] expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"expiring sample snapshot count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count >= 10_000 ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(2, false)]
    [DataRow(2, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void MechanicMarkerScan_ImplementationsPreserveCaseInsensitiveMatching(int count, bool matchLast)
    {
        string value = "Metadata/Terrain/Leagues/Settlers/LostShipment/Node";
        string[] markers = Enumerable.Repeat("not-present", count).ToArray();
        if (matchLast)
            markers[^1] = "lostshipment";

        bool Loop()
        {
            for (int i = 0; i < markers.Length; i++)
                if (value.Contains(markers[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
        bool Linq() => markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
        bool ZLinq() => markers.AsValueEnumerable().Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));

        Loop().Should().Be(matchLast);
        Linq().Should().Be(matchLast);
        ZLinq().Should().Be(matchLast);
        if (BenchmarksEnabled())
            Measure($"mechanic marker scan count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(4, false)]
    [DataRow(4, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void StrategyRuleLookup_ImplementationsPreserveFirstMatchAndMissingValue(int count, bool match)
    {
        TowerBuildRule[] rules = new TowerBuildRule[count];
        Array.Fill(rules, new TowerBuildRule(BlightTowerType.Chilling, default, 1));
        if (match)
            rules[^1] = new TowerBuildRule(BlightTowerType.Fireball, default, 4);
        BlightTowerType type = BlightTowerType.Fireball;

        TowerBuildRule? Loop()
        {
            for (int i = 0; i < rules.Length; i++)
                if (rules[i].TowerType == type)
                    return rules[i];
            return null;
        }
        TowerBuildRule? Linq() => rules.Where(rule => rule.TowerType == type).Select(static rule => (TowerBuildRule?)rule).FirstOrDefault();
        TowerBuildRule? ZLinq() => rules.AsValueEnumerable().Where(rule => rule.TowerType == type).Select(static rule => (TowerBuildRule?)rule).FirstOrDefault();

        Linq().Should().Be(Loop());
        ZLinq().Should().Be(Loop());
        if (BenchmarksEnabled())
            Measure($"strategy rule lookup count={count} match={match}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(128, false)]
    [DataRow(128, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void TerrainRowWidths_ImplementationsPreserveRaggedDetection(int count, bool ragged)
    {
        int[] row = [1, 2, 3];
        List<int[]> rows = Enumerable.Repeat(row, count).ToList();
        if (ragged)
            rows[^1] = [1, 2];
        int width = rows[0].Length;

        bool Loop()
        {
            for (int i = 1; i < rows.Count; i++)
                if (rows[i].Length != width)
                    return true;
            return false;
        }
        bool Linq() => rows.Skip(1).Any(item => item.Length != width);
        bool ZLinq() => rows.AsValueEnumerable().Skip(1).Any(item => item.Length != width);

        Loop().Should().Be(ragged);
        Linq().Should().Be(ragged);
        ZLinq().Should().Be(ragged);
        if (BenchmarksEnabled())
            Measure($"terrain row widths count={count} ragged={ragged}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 1000);
    }

    [DataTestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void FinishedBlightPathways_ImplementationsPreserveSetComparison(int count, bool changed)
    {
        List<BlightPathwayIcon> icons = new(count);
        HashSet<int> finishedBefore = [];
        for (int i = 0; i < count; i++)
        {
            int state = i % 2 == 0 ? 3 : 2;
            icons.Add(new BlightPathwayIcon(i, default, state, default, default, []));
            if (state == 3)
                finishedBefore.Add(i);
        }
        if (changed)
            finishedBefore.Add(-1);

        bool Loop()
        {
            HashSet<int> current = [];
            foreach (BlightPathwayIcon icon in icons)
                if (icon.VisualState == 3)
                    current.Add(icon.Id);
            return finishedBefore.SetEquals(current);
        }
        bool Linq() => finishedBefore.SetEquals(icons.Where(static icon => icon.VisualState == 3).Select(static icon => icon.Id));
        bool ZLinq() => finishedBefore.SetEquals(icons.AsValueEnumerable().Where(static icon => icon.VisualState == 3).Select(static icon => icon.Id).ToArray());

        Loop().Should().Be(!changed);
        Linq().Should().Be(!changed);
        ZLinq().Should().Be(!changed);
        if (BenchmarksEnabled())
            Measure($"finished pathways count={count} changed={changed}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 2 : 5000);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void FinishedBlightPathways_SetComparisonIgnoresDuplicateFinishedIds()
    {
        BlightPathwayIcon[] icons =
        [
            new(7, default, 3, default, default, []),
            new(7, default, 3, default, default, []),
            new(8, default, 2, default, default, [])
        ];
        HashSet<int> finished = [7];
        finished.SetEquals(icons.Where(static icon => icon.VisualState == 3).Select(static icon => icon.Id)).Should().BeTrue();
        finished.SetEquals(icons.AsValueEnumerable().Where(static icon => icon.VisualState == 3).Select(static icon => icon.Id).ToArray()).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void IntegerSum_ReportsOverflowLikeSystemLinq()
    {
        int[] values = [int.MaxValue, 1];
        FluentActions.Invoking(() => values.Sum()).Should().Throw<OverflowException>();
        FluentActions.Invoking(() => values.AsValueEnumerable().Sum()).Should().Throw<OverflowException>();
        FluentActions.Invoking(() => values.AsValueEnumerable().Sum(static value => value)).Should().Throw<OverflowException>();
    }

    [DataTestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void BlockedRectangleScan_ImplementationsPreserveOffsetAndMatchBehavior(int count, bool matchLast)
    {
        IReadOnlyList<RectangleF> rectangles = Enumerable.Range(0, count)
            .Select(static _ => new RectangleF(500, 500, 10, 10)).ToList();
        if (matchLast)
            ((List<RectangleF>)rectangles)[^1] = new RectangleF(10, 20, 10, 10);
        Vector2 point = new(115, 225);
        RectangleF window = new(100, 200, 1280, 720);
        bool Loop() => BlockedAreaHitTestEngine.PointInAnyBlockedUiRectangle(point, rectangles, window);
        bool Linq() => rectangles.Any(rect => BlockedAreaHitTestEngine.PointInBlockedUiRectangle(point, rect, window));
        bool ZLinq() => rectangles.AsValueEnumerable().Any(rect => BlockedAreaHitTestEngine.PointInBlockedUiRectangle(point, rect, window));

        Loop().Should().Be(matchLast);
        Linq().Should().Be(matchLast);
        ZLinq().Should().Be(matchLast);
        if (BenchmarksEnabled())
            Measure($"blocked rectangles count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(32, false)]
    [DataRow(32, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void PrioritySnapshotComparison_ImplementationsPreserveCaseInsensitiveMatching(int count, bool mismatch)
    {
        string[] snapshot = Enumerable.Range(0, count).Select(static value => $"mechanic-{value}").ToArray();
        List<string> current = snapshot.Select(static value => value.ToUpperInvariant()).ToList();
        if (mismatch)
            current[^1] = "different";

        bool expected = !mismatch;
        LoopPriorityEqual(snapshot, current).Should().Be(expected);
        snapshot.SequenceEqual(current, StringComparer.OrdinalIgnoreCase).Should().Be(expected);
        snapshot.AsValueEnumerable().SequenceEqual(current.AsValueEnumerable(), StringComparer.OrdinalIgnoreCase).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"priority comparison count={count} mismatch={mismatch}",
                () => LoopPriorityEqual(snapshot, current),
                () => snapshot.SequenceEqual(current, StringComparer.OrdinalIgnoreCase),
                () => snapshot.AsValueEnumerable().SequenceEqual(current.AsValueEnumerable(), StringComparer.OrdinalIgnoreCase),
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    private static bool LoopPriorityEqual(string[] snapshot, List<string> current)
    {
        if (snapshot.Length != current.Count)
            return false;
        for (int i = 0; i < current.Count; i++)
            if (!string.Equals(snapshot[i], current[i], StringComparison.OrdinalIgnoreCase))
                return false;
        return true;
    }

    [DataTestMethod]
    [DataRow(0, 0)]
    [DataRow(2, LabelLimit)]
    [DataRow(1, LabelLimit)]
    [TestCategory("Regression")]
    public void LabelScan_ImplementationsPreserveOrderAndLimit(int validEvery, int expectedCount)
    {
        IList<LabelSnapshot> labels = CreateLabels(validEvery);
        List<LabelSnapshot> baseline = LoopLabels(labels);
        baseline.Count.Should().Be(expectedCount);
        LinqLabels(labels).Should().Equal(baseline);
        ZLinqLabels(labels).Should().Equal(baseline);

        if (BenchmarksEnabled())
            Measure($"labels validEvery={validEvery}", () => LoopLabels(labels), () => LinqLabels(labels), () => ZLinqLabels(labels));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LabelScan_IndexedTraversalObservesGrowthDuringRead()
    {
        List<LabelSnapshot> baseline = LoopLabels(new GrowingLabelCollection());
        baseline.Select(static label => label.Id).Should().Equal(1, 2);
        ZLinqLabels(new GrowingLabelCollection()).Should().Equal(baseline);
        LinqLabels(new GrowingLabelCollection()).Select(static label => label.Id).Should().Equal(1);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public void EntityLookup_ImplementationsReturnSameEntity(bool matchLast)
    {
        List<EntitySnapshot> entities = CreateEntities(matchLast);
        EntitySnapshot? baseline = LoopEntity(entities);
        baseline.Should().BeSameAs(matchLast ? entities[^1] : null);
        LinqEntity(entities).Should().BeSameAs(baseline);
        ZLinqEntity(entities).Should().BeSameAs(baseline);

        if (BenchmarksEnabled())
            Measure($"entities matchLast={matchLast}", () => LoopEntity(entities), () => LinqEntity(entities), () => ZLinqEntity(entities));
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void FilterProjection_ImplementationsPreserveResults(int count)
    {
        List<int> values = Enumerable.Range(0, count).ToList();
        int[] expected = LoopFilterProject(values);
        LinqFilterProject(values).Should().Equal(expected);
        ZLinqFilterProject(values).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"filter-project count={count}", () => LoopFilterProject(values), () => LinqFilterProject(values), () => ZLinqFilterProject(values));
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void Distinct_ImplementationsPreserveResults(int count)
    {
        List<int> values = Enumerable.Range(0, count).Select(static value => value % 128).ToList();
        int[] expected = LoopDistinct(values);
        LinqDistinct(values).Should().Equal(expected);
        ZLinqDistinct(values).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"distinct count={count}", () => LoopDistinct(values), () => LinqDistinct(values), () => ZLinqDistinct(values));
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void Ordering_ImplementationsPreserveResults(int count)
    {
        List<int> values = Enumerable.Range(0, count).Select(static value => (value * 997) % 1009).ToList();
        int[] expected = LoopOrder(values);
        LinqOrder(values).Should().Equal(expected);
        ZLinqOrder(values).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"order count={count}", () => LoopOrder(values), () => LinqOrder(values), () => ZLinqOrder(values), 10, 2);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public void CategoryRuleLookup_ImplementationsPreserveResults(bool hasMatch)
    {
        IReadOnlyList<string> rules = ["quest-item", "quest-gem", "quest-token", "quest-key"];
        IReadOnlyList<string> whitelist = hasMatch ? ["currency", "QUEST-KEY"] : ["currency", "unique"];
        bool expected = LoopRuleLookup(rules, whitelist);
        expected.Should().Be(hasMatch);
        LinqRuleLookup(rules, whitelist).Should().Be(expected);
        ZLinqRuleLookup(rules, whitelist).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"category rule match={hasMatch}", () => LoopRuleLookup(rules, whitelist), () => LinqRuleLookup(rules, whitelist), () => ZLinqRuleLookup(rules, whitelist));
    }

    [DataTestMethod]
    [DataRow(12, false)]
    [DataRow(12, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void MetadataIdentifierScan_ImplementationsPreserveResults(int count, bool matchLast)
    {
        IReadOnlyList<string> rules = Enumerable.Repeat("not-in-path", count - 1)
            .Append(matchLast ? "all:Chest|Reward" : "also-absent").ToArray();
        const string path = "Metadata/Chests/Reward";
        bool expected = MetadataIdentifierMatcher.ContainsAny(path, string.Empty, rules);
        expected.Should().Be(matchLast);
        LinqMetadataScan(rules, path, string.Empty).Should().Be(expected);
        ZLinqMetadataScan(rules, path, string.Empty).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"metadata scan count={count} matchLast={matchLast}",
                () => MetadataIdentifierMatcher.ContainsAny(path, string.Empty, rules),
                () => LinqMetadataScan(rules, path, string.Empty),
                () => ZLinqMetadataScan(rules, path, string.Empty),
                warmup: count == InputCount ? 3 : 100,
                operationsPerSample: count == InputCount ? 2 : 5000);
    }

    private static bool LinqMetadataScan(IReadOnlyList<string> rules, string path, string itemName)
        => rules.Any(rule => MetadataIdentifierMatcher.ContainsSingle(path, itemName, rule));

    private static bool ZLinqMetadataScan(IReadOnlyList<string> rules, string path, string itemName)
        => rules.AsValueEnumerable().Any(rule => MetadataIdentifierMatcher.ContainsSingle(path, itemName, rule));

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void StableOrdering_ImplementationsPreserveEqualKeyOrder(int count)
    {
        List<SortSnapshot> values = Enumerable.Range(0, count).Select(static value => new SortSnapshot(value % 128, value)).ToList();
        SortSnapshot[] expected = LoopStableOrder(values);
        LinqStableOrder(values).Should().Equal(expected);
        ZLinqStableOrder(values).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"stable order count={count}", () => LoopStableOrder(values), () => LinqStableOrder(values), () => ZLinqStableOrder(values), 10, 2);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void CompoundFloatingOrdering_PreservesTiesAndNonFiniteKeys()
    {
        (float Control, float Distance, float X, float Y, int Sequence)[] values =
        [
            (float.NaN, 1, 2, 3, 0),
            (0, float.PositiveInfinity, 1, 1, 1),
            (0, 2, 3, 4, 2),
            (0, 2, 3, 4, 3),
            (float.NegativeInfinity, 0, 0, 0, 4),
            (float.NaN, 1, 2, 3, 5),
            (-0f, 2, 3, 4, 6),
            (float.PositiveInfinity, 0, 0, 0, 7)
        ];

        for (int offset = 0; offset < values.Length; offset++)
        {
            var rotated = values.Skip(offset).Concat(values.Take(offset)).ToArray();
            int[] expected = rotated.OrderBy(static item => item.Control).ThenBy(static item => item.Distance)
                .ThenBy(static item => item.X).ThenBy(static item => item.Y).Select(static item => item.Sequence).ToArray();
            int[] actual = rotated.AsValueEnumerable().OrderBy(static item => item.Control).ThenBy(static item => item.Distance)
                .ThenBy(static item => item.X).ThenBy(static item => item.Y).Select(static item => item.Sequence).ToArray();
            actual.Should().Equal(expected, $"for rotation {offset}");
        }
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void CompoundFloatingOrdering_ImplementationsAgreeAtScale(int count)
    {
        (float Control, float Distance, float X, float Y, int Sequence)[] values = new (float, float, float, float, int)[count];
        for (int i = 0; i < values.Length; i++)
            values[i] = (i % 7, i % 11, i % 5, i % 3, i);

        (float Control, float Distance, float X, float Y, int Sequence)[] Baseline()
        {
            var result = (ValueTuple<float, float, float, float, int>[])values.Clone();
            Array.Sort(result, static (left, right) => left.CompareTo(right));
            return result;
        }
        (float Control, float Distance, float X, float Y, int Sequence)[] Linq()
            => values.OrderBy(static item => item.Control).ThenBy(static item => item.Distance)
                .ThenBy(static item => item.X).ThenBy(static item => item.Y).ToArray();
        (float Control, float Distance, float X, float Y, int Sequence)[] ZLinq()
            => values.AsValueEnumerable().OrderBy(static item => item.Control).ThenBy(static item => item.Distance)
                .ThenBy(static item => item.X).ThenBy(static item => item.Y).ToArray();

        var expected = Baseline();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"compound floating order count={count}", Baseline, Linq, ZLinq,
                warmup: count == InputCount ? 2 : 100, operationsPerSample: count == InputCount ? 1 : 1000,
                labels: ["Array.Sort", "System.Linq", "ZLinq"]);
    }

    [DataTestMethod]
    [DataRow(32)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void GroupOrdering_ImplementationsPreserveCounts(int count)
    {
        List<int> values = Enumerable.Range(0, count).Select(static value => (value * 997) % 128).ToList();
        (int Key, int Count)[] expected = LoopGroupOrder(values);
        LinqGroupOrder(values).Should().Equal(expected);
        ZLinqGroupOrder(values).Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"group order count={count}", () => LoopGroupOrder(values), () => LinqGroupOrder(values), () => ZLinqGroupOrder(values), 10, 2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void GroupOrdering_PreservesMemberOrderWithinEveryPriority()
    {
        (int Priority, string Name)[] values = [(2, "a"), (1, "b"), (2, "c"), (1, "d"), (2, "e")];
        string[][] expected = values.GroupBy(static value => value.Priority).OrderBy(static group => group.Key)
            .Select(static group => group.Select(static value => value.Name).ToArray()).ToArray();
        string[][] actual = values.AsValueEnumerable().GroupBy(static value => value.Priority).OrderBy(static group => group.Key)
            .Select(static group => group.Select(static value => value.Name).ToArray()).ToArray();

        actual.Should().HaveCount(expected.Length);
        for (int index = 0; index < expected.Length; index++)
            actual[index].Should().Equal(expected[index]);
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(false)]
    [DataRow(true)]
    public void FloatingMinimum_PreservesNaNAndInfinitySemantics(bool nanFirst)
    {
        float[] values = nanFirst
            ? [float.NaN, float.PositiveInfinity, -1f]
            : [float.PositiveInfinity, -1f, float.NaN];
        float expected = values.Min(static value => value);
        float actual = values.AsValueEnumerable().Min(static value => value);
        float.IsNaN(actual).Should().Be(float.IsNaN(expected));
        if (!float.IsNaN(expected))
            actual.Should().Be(expected);
        float[] finiteAndInfinite = [float.PositiveInfinity, 7f, float.NegativeInfinity, 2f];
        finiteAndInfinite.AsValueEnumerable().Min(static value => value)
            .Should().Be(finiteAndInfinite.Min(static value => value));
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void FloatingMinimum_ZLinqContinuesSelectorAfterNaN(int nanIndex)
    {
        float[] values = [3f, 2f, 1f];
        values[nanIndex] = float.NaN;
        List<float> systemReads = [];
        List<float> zlinqReads = [];

        float systemResult = values.Min(value => { systemReads.Add(value); return value; });
        float zlinqResult = values.AsValueEnumerable().Min(value => { zlinqReads.Add(value); return value; });

        float.IsNaN(zlinqResult).Should().Be(float.IsNaN(systemResult));
        systemReads.Should().Equal(values.Take(nanIndex + 1));
        zlinqReads.Should().Equal(values);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("EdgeCase")]
    public void ListAny_ObservesMutationsLikeSystemLinq(bool remove)
    {
        static (bool Result, string? Error, int[] Seen) Probe(bool useZLinq, bool remove)
        {
            List<int> values = [1, 2, 3];
            List<int> seen = [];
            bool Predicate(int value)
            {
                seen.Add(value);
                if (value == 1)
                {
                    if (remove)
                        values.RemoveAt(2);
                    else
                        values.Add(4);
                }
                return value == 4;
            }

            try
            {
                bool result = useZLinq ? values.AsValueEnumerable().Any(Predicate) : values.Any(Predicate);
                return (result, null, seen.ToArray());
            }
            catch (Exception ex)
            {
                return (false, ex.GetType().Name, seen.ToArray());
            }
        }

        var expected = Probe(false, remove);
        var actual = Probe(true, remove);
        actual.Result.Should().Be(expected.Result);
        actual.Error.Should().Be(expected.Error);
        actual.Seen.Should().Equal(expected.Seen);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(20)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void SettingsSnapshots_PreserveSetAndDictionaryEnumerationOrder(int count)
    {
        HashSet<int> set = Enumerable.Range(0, count).ToHashSet();
        Dictionary<int, string> dictionary = Enumerable.Range(0, count).ToDictionary(static value => value, static value => value.ToString());
        if (count > 2)
        {
            set.Remove(1);
            set.Add(count + 1);
            dictionary.Remove(1);
            dictionary.Add(count + 1, "replacement");
        }

        int[] Loop()
        {
            int[] snapshot = new int[set.Count];
            set.CopyTo(snapshot);
            return snapshot;
        }
        int[] Linq() => set.ToArray();
        int[] ZLinq() => set.AsValueEnumerable().ToArray();

        int[] expected = Linq();
        Loop().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        dictionary.AsValueEnumerable().ToArray().Should().Equal(dictionary.ToArray());
        if (BenchmarksEnabled())
            Measure($"settings set snapshot count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(20)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void SavedPrioritySanitization_ImplementationsPreserveFirstOccurrence(int count)
    {
        string[] defaults = HostGame.IsPoE2 ? UltimatumModifiersConstants.PoE2DefaultPriority : UltimatumModifiersConstants.AllModifierNames;
        HashSet<string> valid = new(defaults, StringComparer.OrdinalIgnoreCase);
        List<string> saved = new(count);
        for (int i = 0; i < count; i++)
            saved.Add(i % 5 == 0 ? "unknown" : defaults[i % defaults.Length]);

        List<string> Loop()
        {
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            List<string> result = new(saved.Count);
            foreach (string value in saved)
                if (!string.IsNullOrWhiteSpace(value) && valid.Contains(value) && seen.Add(value))
                    result.Add(value);
            foreach (string value in defaults)
                if (seen.Add(value)) result.Add(value);
            return result;
        }
        List<string> Linq()
        {
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            List<string> result = saved.Where(value => !string.IsNullOrWhiteSpace(value) && valid.Contains(value) && seen.Add(value)).ToList();
            foreach (string value in defaults)
                if (seen.Add(value)) result.Add(value);
            return result;
        }
        List<string> ZLinq()
        {
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            List<string> result = saved.AsValueEnumerable().Where(value => !string.IsNullOrWhiteSpace(value) && valid.Contains(value) && seen.Add(value)).ToList();
            foreach (string value in defaults)
                if (seen.Add(value)) result.Add(value);
            return result;
        }

        List<string> expected = Loop();
        Linq().Should().Equal(expected);
        ZLinq().Should().Equal(expected);
        if (BenchmarksEnabled())
            Measure($"saved priority count={count}", () => Loop().Count, () => Linq().Count, () => ZLinq().Count,
                operationsPerSample: count == InputCount ? 8 : 1000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BreakdownSnapshot_ImplementationsPreserveSampledSections()
    {
        var monitor = new PerformanceMonitor(new ClickItSettings());
        monitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickContextStageIndex, 128, 1.5);
        monitor.RecordBreakdownStage(ProcessingSection.Blight, PerformanceMonitor.BlightEventsStageIndex, 512, 2.5);
        FieldInfo field = typeof(PerformanceMonitor).GetField("_breakdownStores", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var stores = (Dictionary<ProcessingSection, BreakdownStageStore>)field.GetValue(monitor)!;

        Dictionary<ProcessingSection, BreakdownStats> Loop()
        {
            Dictionary<ProcessingSection, BreakdownStats> result = [];
            foreach (var entry in stores)
            {
                BreakdownStats stats = entry.Value.GetStats();
                if (stats.SampleCount > 0)
                    result[entry.Key] = stats;
            }
            return result;
        }
        Dictionary<ProcessingSection, BreakdownStats> Linq() => stores.Select(static entry => (entry.Key, Stats: entry.Value.GetStats()))
            .Where(static entry => entry.Stats.SampleCount > 0).ToDictionary(static entry => entry.Key, static entry => entry.Stats);
        IReadOnlyDictionary<ProcessingSection, BreakdownStats> ZLinq() => monitor.GetBreakdownStats();

        var expected = Loop();
        Linq().Keys.Should().Equal(expected.Keys);
        ZLinq().Keys.Should().Equal(expected.Keys);
        foreach (var entry in expected)
            ZLinq()[entry.Key].SampleCount.Should().Be(entry.Value.SampleCount);
        if (BenchmarksEnabled())
            Measure("breakdown snapshot", () => Loop().Count, () => Linq().Count, () => ZLinq().Count, operationsPerSample: 1000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void IntervalSnapshot_ImplementationsPreserveSampledKinds()
    {
        long now = 100_000;
        var store = new IntervalTimingStore(() => now);
        store.Mark(IntervalKind.Click);
        store.Mark(IntervalKind.Blight);
        now += 50;
        store.Mark(IntervalKind.Click);
        now += 25;
        store.Mark(IntervalKind.Blight);
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var buffers = (Dictionary<IntervalKind, ExpiringSampleBuffer>)typeof(IntervalTimingStore).GetField("_buffers", fields)!.GetValue(store)!;
        object sync = typeof(IntervalTimingStore).GetField("_lock", fields)!.GetValue(store)!;

        Dictionary<IntervalKind, IntervalTimingSnapshot> Loop()
        {
            lock (sync)
            {
                Dictionary<IntervalKind, IntervalTimingSnapshot> result = [];
                foreach (var entry in buffers)
                {
                    (double last, double avg, double max, long count) = entry.Value.Stats;
                    if (count > 0)
                        result[entry.Key] = new IntervalTimingSnapshot(last, avg, max, count);
                }
                return result;
            }
        }
        Dictionary<IntervalKind, IntervalTimingSnapshot> Linq()
        {
            lock (sync)
                return buffers.Select(static entry => (entry.Key, Stats: entry.Value.Stats))
                    .Where(static entry => entry.Stats.SampleCount > 0)
                    .ToDictionary(static entry => entry.Key, static entry => new IntervalTimingSnapshot(
                        entry.Stats.Last, entry.Stats.Average, entry.Stats.Max, entry.Stats.SampleCount));
        }
        IReadOnlyDictionary<IntervalKind, IntervalTimingSnapshot> ZLinq() => store.GetSnapshots();

        var expected = Loop();
        Linq().Should().BeEquivalentTo(expected);
        ZLinq().Should().BeEquivalentTo(expected);
        if (BenchmarksEnabled())
            Measure("interval snapshot", () => Loop().Count, () => Linq().Count, () => ZLinq().Count, operationsPerSample: 1000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AllocationSnapshot_ImplementationsPreserveSampledSections()
    {
        var monitor = new PerformanceMonitor(new ClickItSettings());
        monitor.RecordAllocation(ProcessingSection.Unknown, 999);
        monitor.RecordAllocation(ProcessingSection.Click, 128);
        monitor.RecordAllocation(ProcessingSection.Label, 512);

        Dictionary<ProcessingSection, GcAllocationSnapshot> Loop()
        {
            Dictionary<ProcessingSection, GcAllocationSnapshot> result = [];
            foreach (ProcessingSection section in Enum.GetValues<ProcessingSection>())
            {
                if (section == ProcessingSection.Unknown)
                    continue;
                GcAllocationSnapshot stats = monitor.GetAllocationStats(section);
                if (stats.SampleCount > 0)
                    result[section] = stats;
            }
            return result;
        }
        Dictionary<ProcessingSection, GcAllocationSnapshot> Linq() => Enum.GetValues<ProcessingSection>()
            .Where(static section => section != ProcessingSection.Unknown)
            .Select(section => (Section: section, Stats: monitor.GetAllocationStats(section)))
            .Where(static entry => entry.Stats.SampleCount > 0)
            .ToDictionary(static entry => entry.Section, static entry => entry.Stats);
        Dictionary<ProcessingSection, GcAllocationSnapshot> ZLinq() => Enum.GetValues<ProcessingSection>().AsValueEnumerable()
            .Where(static section => section != ProcessingSection.Unknown)
            .Select(section => (Section: section, Stats: monitor.GetAllocationStats(section)))
            .Where(static entry => entry.Stats.SampleCount > 0)
            .ToDictionary(static entry => entry.Section, static entry => entry.Stats);

        var expected = Loop();
        Linq().Keys.Should().Equal(expected.Keys);
        ZLinq().Keys.Should().Equal(expected.Keys);
        monitor.GetDebugSnapshot().Allocations!.Keys.Should().Equal(expected.Keys);
        if (BenchmarksEnabled())
            Measure("allocation snapshot", () => Loop().Count, () => Linq().Count, () => ZLinq().Count, operationsPerSample: 1000);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public void InteractionRules_ImplementationsPreserveFirstMatch(bool matchLast)
    {
        var rules = (Func<InteractionRuleContext, string?>[])typeof(InteractionMechanicRuleCatalog)
            .GetField("OrderedRules", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
        var policy = InteractionRuleTestFactory.CreateInventoryInteractionPolicy(allowClosedDoorPast: false);
        ClickSettings settings = new() { ClickBreach = matchLast };
        string path = matchLast ? "Metadata/" + Constants.Brequel : "Metadata/NoMatchingMechanic";
        InteractionRuleContext context = new(settings, path, label, null, policy);

        string? Loop()
        {
            for (int i = 0; i < rules.Length; i++)
            {
                string? result = rules[i](context);
                if (!string.IsNullOrWhiteSpace(result))
                    return result;
            }
            return null;
        }
        string? Linq() => rules.Select(rule => rule(context)).FirstOrDefault(static result => !string.IsNullOrWhiteSpace(result));
        string? ZLinq() => rules.AsValueEnumerable().Select(rule => rule(context)).FirstOrDefault(static result => !string.IsNullOrWhiteSpace(result));

        string? expected = Loop();
        expected.Should().Be(matchLast ? MechanicIds.BreachNodes : null);
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        InteractionMechanicRuleCatalog.TryResolve(settings, path, label, null, policy).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"interaction rules last={matchLast}", Loop, Linq, ZLinq, operationsPerSample: 1000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void InteractionRuleQueries_StopAfterFirstNonblankResult()
    {
        int calls = 0;
        Func<string?>[] rules =
        [
            () => { calls++; return null; },
            () => { calls++; return " "; },
            () => { calls++; return "match"; },
            () => throw new InvalidOperationException("Later rules must not run.")
        ];

        rules.Select(static rule => rule()).FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value)).Should().Be("match");
        calls.Should().Be(3);
        calls = 0;
        rules.AsValueEnumerable().Select(static rule => rule()).FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value)).Should().Be("match");
        calls.Should().Be(3);
    }

    [DataTestMethod]
    [DataRow(MechanicIds.SettlersCrimsonIronMarker)]
    [DataRow(MechanicIds.SettlersVerisiumMarker + "/Child")]
    [DataRow(MechanicIds.SettlersVerisiumMarker + "/VerisiumBossSubAreaTransition")]
    [DataRow("Metadata/NoMatchingMechanic")]
    [TestCategory("Regression")]
    public void SettlersRuleLookup_ImplementationsPreserveResult(string path)
    {
        var rules = ((string MechanicId, string Marker, bool Exclude)[])typeof(MechanicRuleCatalog)
            .GetField("SettlersOreRules", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        bool Matches((string MechanicId, string Marker, bool Exclude) rule)
            => path.StartsWith(rule.Marker, StringComparison.OrdinalIgnoreCase)
                && (path.Length == rule.Marker.Length || path[rule.Marker.Length] == '/')
                && (!rule.Exclude || !path.Contains(MechanicIds.VerisiumBossSubAreaTransitionPathMarker, StringComparison.OrdinalIgnoreCase));
        string? Loop() => MechanicRuleCatalog.TryResolveSettlersOreMechanicId(path, out string? result) ? result : null;
        string? Linq() => rules.Where(Matches).Select(static rule => rule.MechanicId).FirstOrDefault();
        string? ZLinq() => rules.AsValueEnumerable().Where(Matches).Select(static rule => rule.MechanicId).FirstOrDefault();

        string? expected = Loop();
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure("settlers rule " + path, Loop, Linq, ZLinq, operationsPerSample: 1000);
    }

    [DataTestMethod]
    [DataRow(0, false)]
    [DataRow(20, false)]
    [DataRow(20, true)]
    [DataRow(InputCount, false)]
    [DataRow(InputCount, true)]
    [TestCategory("Regression")]
    public void InventoryMetadataSearch_ImplementationsPreserveMatchAndNullBehavior(int count, bool matchLast)
    {
        List<string?> paths = new(count);
        for (int i = 0; i < count; i++)
            paths.Add(i == count - 1 && matchLast ? "Metadata/Quest/STONEOFPASSAGE" : i % 3 == 0 ? null : "Metadata/Items/Other");
        string needle = string.Concat("Stone", "OfPassage");

        bool Loop()
        {
            for (int i = 0; i < paths.Count; i++)
                if ((paths[i] ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
        bool Linq() => paths.Any(path => (path ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase));
        bool ZLinq() => paths.AsValueEnumerable().Any(path => (path ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase));

        bool expected = count > 0 && matchLast;
        Loop().Should().Be(expected);
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"inventory metadata count={count} matchLast={matchLast}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow("Metadata/Items/Currency/CurrencyModValues")]
    [DataRow("Metadata/Items/Currency/CurrencyGreaterEssence")]
    [DataRow("Metadata/Items/Armours/Helmet")]
    [TestCategory("Regression")]
    public void GeneralCurrencyClassification_ImplementationsPreserveResults(string path)
    {
        string[] exceptions = ItemCategoryCatalog.All
            .Where(static category => category.Id != "currency" && category.IsAvailable(isPoE2: true))
            .SelectMany(static category => category.GetMetadataIdentifiers(isPoE2: true))
            .Where(static identifier => identifier.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        bool Loop()
        {
            if (!path.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (string identifier in exceptions)
                if (path.Contains(identifier, StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        }
        bool Linq() => path.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase)
            && !exceptions.Any(identifier => path.Contains(identifier, StringComparison.OrdinalIgnoreCase));
        bool ZLinq() => ZLinqGeneralCurrency(path, exceptions);

        bool expected = Loop();
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        ItemCategoryCatalog.IsPoE2GeneralCurrency(path).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure("general currency " + path, Loop, Linq, ZLinq, operationsPerSample: 5000);
    }

    private static bool ZLinqGeneralCurrency(string path, string[] exceptions)
        => path.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase)
            && !exceptions.AsValueEnumerable().Any(identifier => path.Contains(identifier, StringComparison.OrdinalIgnoreCase));

    [DataTestMethod]
    [DataRow("Blood Mist IV")]
    [DataRow("Blood Mist")]
    [DataRow("Blood Mist\tIV")]
    [DataRow("Blood Mist ii")]
    [TestCategory("Regression")]
    public void ModifierTierSuffix_ImplementationsPreserveFirstMatch(string input)
    {
        string[] suffixes = [" I", " II", " III", " IV"];
        string? Loop()
        {
            foreach (string suffix in suffixes)
                if (input.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return input[..^suffix.Length].Trim();
            return null;
        }
        string? Linq()
        {
            string? suffix = suffixes.FirstOrDefault(candidate => input.EndsWith(candidate, StringComparison.OrdinalIgnoreCase));
            return suffix == null ? null : input[..^suffix.Length].Trim();
        }
        string? ZLinq() => UltimatumModifierGroupCatalog.TryGetUltimatumModifierBaseName(input, out string name) ? name : null;

        string? expected = Loop();
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure("modifier tier " + input, Loop, Linq, ZLinq, operationsPerSample: 5000);
    }

    [DataTestMethod]
    [DataRow("Blood Mist IV")]
    [DataRow("Blood Mist")]
    [DataRow("Blood Mist\tIV")]
    [DataRow("Blood Mist ii")]
    [TestCategory("Regression")]
    public void ModifierDescriptionSuffix_ImplementationsPreserveFirstMatch(string input)
    {
        string[] suffixes = ["I", "II", "III", "IV"];
        string? Loop()
        {
            foreach (string suffix in suffixes)
                if (input.EndsWith(" " + suffix, StringComparison.OrdinalIgnoreCase))
                    return suffix;
            return null;
        }
        string? Linq() => suffixes.FirstOrDefault(candidate => input.EndsWith(" " + candidate, StringComparison.OrdinalIgnoreCase));
        string? ZLinq() => suffixes.AsValueEnumerable().FirstOrDefault(candidate =>
            input.Length > candidate.Length && input[input.Length - candidate.Length - 1] == ' '
            && input.EndsWith(candidate, StringComparison.OrdinalIgnoreCase));

        string? expected = Loop();
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        if (BenchmarksEnabled())
            Measure("description tier " + input, Loop, Linq, ZLinq, operationsPerSample: 5000);
    }

    [DataTestMethod]
    [DataRow(4)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void ElementPatternLookup_ImplementationsPreserveLastMatch(int count)
    {
        string[] patterns = new string[count];
        Array.Fill(patterns, "missing");
        patterns[^1] = "marker";
        string text = "element marker text";
        bool Loop()
        {
            for (int i = 0; i < patterns.Length; i++)
                if (text.Contains(patterns[i], StringComparison.Ordinal))
                    return true;
            return false;
        }
        bool Linq() => patterns.Any(pattern => text.Contains(pattern, StringComparison.Ordinal));
        bool ZLinq() => patterns.AsValueEnumerable().Any(pattern => text.Contains(pattern, StringComparison.Ordinal));

        Loop().Should().BeTrue();
        Linq().Should().BeTrue();
        ZLinq().Should().BeTrue();
        if (BenchmarksEnabled())
            Measure($"element patterns count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(4)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void PhasedStrategyRuleLookup_ImplementationsPreserveFirstMatch(int count)
    {
        TowerBuildRule[] rules = new TowerBuildRule[count];
        for (int i = 0; i < count; i++)
            rules[i] = new TowerBuildRule(BlightTowerType.Chilling, TowerBuildPriority.Critical, 1, Specialization: -1);
        rules[^1] = rules[^1] with { Specialization = 0 };
        IReadOnlyList<TowerBuildRule> source = rules;
        TowerBuildRule Loop()
        {
            for (int i = 0; i < source.Count; i++)
                if (source[i].Specialization >= 0)
                    return source[i];
            throw new InvalidOperationException();
        }
        TowerBuildRule Linq() => source.First(static rule => rule.Specialization >= 0);
        TowerBuildRule ZLinq() => source.AsValueEnumerable().First(static rule => rule.Specialization >= 0);
        Linq().Should().Be(Loop());
        ZLinq().Should().Be(Loop());
        if (BenchmarksEnabled())
            Measure($"phased strategy rule count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow(16)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void BlightSupportLookup_ImplementationsPreserveResults(int count)
    {
        (NumVector2 Position, float RadiusSq)[] supports = new (NumVector2, float)[count];
        for (int i = 0; i < count; i++)
            supports[i] = (new NumVector2(i + 100, 100), 25);
        NumVector2 tower = default;
        LoopBlightSupport(supports, tower).Should().BeFalse();
        LinqBlightSupport(supports, tower).Should().BeFalse();
        ZLinqBlightSupport(supports, tower).Should().BeFalse();
        if (BenchmarksEnabled())
            Measure($"blight support count={count}", () => LoopBlightSupport(supports, tower), () => LinqBlightSupport(supports, tower), () => ZLinqBlightSupport(supports, tower));
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(InputCount)]
    [TestCategory("Regression")]
    public void UltimatumSaturationCount_ImplementationsPreserveResults(int count)
    {
        var values = new List<UltimatumPanelChoiceCandidate>(count);
        for (int i = 0; i < count; i++)
            values.Add(new UltimatumPanelChoiceCandidate(null!, "modifier", i, (i & 1) == 0));
        IReadOnlyList<UltimatumPanelChoiceCandidate> candidates = values;

        int Loop()
        {
            int saturated = 0;
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].IsSaturated)
                    saturated++;
            return saturated;
        }
        int Linq() => candidates.Count(static candidate => candidate.IsSaturated);
        int ZLinq() => candidates.AsValueEnumerable().Count(static candidate => candidate.IsSaturated);

        int expected = (count + 1) / 2;
        Loop().Should().Be(expected);
        Linq().Should().Be(expected);
        ZLinq().Should().Be(expected);
        UltimatumPanelChoiceCollector.ResolveGruelingSaturation(candidates, static _ => false,
            out _, out _, out _, out int actual);
        actual.Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"ultimatum saturation count={count}", Loop, Linq, ZLinq,
                operationsPerSample: count == InputCount ? 8 : 5000);
    }

    [DataTestMethod]
    [DataRow("Basic Currency Items dropped by slain Enemies have 15% chance to be Duplicated")]
    [DataRow("A-3 \u00e9 \u03a9 \u6f22 \ud83d\ude42")]
    [DataRow("")]
    [TestCategory("Regression")]
    public void AltarTextNormalization_ImplementationsPreserveUnicodeCharacters(string value)
    {
        string expected = AltarModMatcher.NormalizeLetters(value);
        LinqNormalizeLetters(value).Should().Be(expected);
        ZLinqNormalizeLetters(value).Should().Be(expected);
        if (BenchmarksEnabled())
            Measure($"altar normalize length={value.Length}", () => AltarModMatcher.NormalizeLetters(value),
                () => LinqNormalizeLetters(value), () => ZLinqNormalizeLetters(value));
    }

    private static bool BenchmarksEnabled()
        => Environment.GetEnvironmentVariable("CLICKIT_RUN_LINQ_BENCHMARKS") == "1";

    private void Measure<T>(string scenario, Func<T> loop, Func<T> linq, Func<T> zlinq, int warmup = 100, int operationsPerSample = OperationsPerSample, string[]? labels = null)
    {
        Func<T>[] actions = [loop, linq, zlinq];
        string[] names = labels ?? ["for", "System.Linq", "ZLinq"];
        double[][] milliseconds = [new double[Samples], new double[Samples], new double[Samples]];
        long[][] allocated = [new long[Samples], new long[Samples], new long[Samples]];
        for (int i = 0; i < warmup; i++)
            foreach (Func<T> action in actions)
                BenchmarkSink<T>.Value = action();

        for (int sample = 0; sample < Samples; sample++)
        {
            // Rotate the order to reduce bias from consistently going first or last.
            for (int offset = 0; offset < actions.Length; offset++)
            {
                int index = (sample + offset) % actions.Length;
                long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                for (int operation = 0; operation < operationsPerSample; operation++)
                    BenchmarkSink<T>.Value = actions[index]();
                long elapsed = Stopwatch.GetTimestamp() - start;
                milliseconds[index][sample] = elapsed * 1000.0 / Stopwatch.Frequency / operationsPerSample;
                allocated[index][sample] = (GC.GetAllocatedBytesForCurrentThread() - beforeBytes) / operationsPerSample;
            }
        }

        BenchmarkSink<T>.Value = default!;
        for (int i = 0; i < actions.Length; i++)
        {
            Array.Sort(milliseconds[i]);
            Array.Sort(allocated[i]);
            TestContext.WriteLine($"BENCH | {scenario} | {names[i]} | median {milliseconds[i][Samples / 2]:F6} ms/op | {allocated[i][Samples / 2]} B/op | samples={Samples} operations={operationsPerSample}");
        }
    }

    private static IList<LabelSnapshot> CreateLabels(int validEvery)
    {
        List<LabelSnapshot> labels = new(InputCount);
        for (int i = 0; i < InputCount; i++)
            labels.Add(new LabelSnapshot(i, validEvery != 0 && i % validEvery == 0));
        return labels;
    }

    private static List<EntitySnapshot> CreateEntities(bool matchLast)
    {
        List<EntitySnapshot> entities = new(InputCount);
        for (int i = 0; i < InputCount; i++)
            entities.Add(new EntitySnapshot(i + 1));
        if (matchLast)
            entities[^1] = new EntitySnapshot(-1);
        return entities;
    }

    // Mirrors the valid-label cap and encounter order, with validity already cached.
    private static List<LabelSnapshot> LoopLabels(IList<LabelSnapshot> labels)
    {
        List<LabelSnapshot> result = new(SystemMath.Min(labels.Count, LabelLimit));
        for (int i = 0; i < labels.Count && result.Count < LabelLimit; i++)
            if (labels[i].Valid)
                result.Add(labels[i]);
        return result;
    }

    private static List<LabelSnapshot> LinqLabels(IList<LabelSnapshot> labels)
        => labels.Where(static label => label.Valid).Take(LabelLimit).ToList();

    private static List<LabelSnapshot> ZLinqLabels(IList<LabelSnapshot> labels)
        => labels.AsValueEnumerable().Where(static label => label.Valid).Take(LabelLimit).ToList();

    // Models a full retained-entity address lookup with already-read addresses.
    private static EntitySnapshot? LoopEntity(List<EntitySnapshot> entities)
    {
        for (int i = 0; i < entities.Count; i++)
            if (entities[i].Address == -1)
                return entities[i];
        return null;
    }

    private static EntitySnapshot? LinqEntity(List<EntitySnapshot> entities)
        => entities.FirstOrDefault(static entity => entity.Address == -1);

    private static EntitySnapshot? ZLinqEntity(List<EntitySnapshot> entities)
        => entities.AsValueEnumerable().FirstOrDefault(static entity => entity.Address == -1);

    private static int[] LoopFilterProject(List<int> values)
    {
        List<int> result = [];
        for (int i = 0; i < values.Count; i++)
            if (values[i] % 3 == 0)
                result.Add(values[i] * 2);
        return result.ToArray();
    }

    private static int[] LinqFilterProject(List<int> values)
        => values.Where(static value => value % 3 == 0).Select(static value => value * 2).ToArray();

    private static int[] ZLinqFilterProject(List<int> values)
        => values.AsValueEnumerable().Where(static value => value % 3 == 0).Select(static value => value * 2).ToArray();

    private static int[] LoopDistinct(List<int> values)
    {
        HashSet<int> seen = [];
        List<int> result = [];
        for (int i = 0; i < values.Count; i++)
            if (seen.Add(values[i]))
                result.Add(values[i]);
        return result.ToArray();
    }

    private static int[] LinqDistinct(List<int> values) => values.Distinct().ToArray();

    private static int[] ZLinqDistinct(List<int> values) => values.AsValueEnumerable().Distinct().ToArray();

    private static int[] LoopOrder(List<int> values)
    {
        int[] result = new int[values.Count];
        for (int i = 0; i < values.Count; i++)
            result[i] = values[i];
        Array.Sort(result);
        return result;
    }

    private static int[] LinqOrder(List<int> values) => values.OrderBy(static value => value).ToArray();

    private static int[] ZLinqOrder(List<int> values) => values.AsValueEnumerable().OrderBy(static value => value).ToArray();

    // Uses the same case-insensitive nested membership rule as item category classification.
    private static bool LoopRuleLookup(IReadOnlyList<string> rules, IReadOnlyList<string> whitelist)
    {
        for (int i = 0; i < rules.Count; i++)
            for (int j = 0; j < whitelist.Count; j++)
                if (string.Equals(rules[i], whitelist[j], StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    private static bool LinqRuleLookup(IReadOnlyList<string> rules, IReadOnlyList<string> whitelist)
        => rules.Any(rule => whitelist.Contains(rule, StringComparer.OrdinalIgnoreCase));

    private static bool ZLinqRuleLookup(IReadOnlyList<string> rules, IReadOnlyList<string> whitelist)
        => rules.AsValueEnumerable().Any(rule => whitelist.AsValueEnumerable().Contains(rule, StringComparer.OrdinalIgnoreCase));

    private static SortSnapshot[] LoopStableOrder(List<SortSnapshot> values)
    {
        SortSnapshot[] result = new SortSnapshot[values.Count];
        for (int i = 0; i < values.Count; i++)
            result[i] = values[i];
        Array.Sort(result, static (left, right) => left.Key != right.Key ? left.Key.CompareTo(right.Key) : left.Order.CompareTo(right.Order));
        return result;
    }

    private static SortSnapshot[] LinqStableOrder(List<SortSnapshot> values)
        => values.OrderBy(static item => item.Key).ToArray();

    private static SortSnapshot[] ZLinqStableOrder(List<SortSnapshot> values)
        => values.AsValueEnumerable().OrderBy(static item => item.Key).ToArray();

    private static (int Key, int Count)[] LoopGroupOrder(List<int> values)
    {
        Dictionary<int, int> counts = [];
        for (int i = 0; i < values.Count; i++)
            counts[values[i]] = counts.GetValueOrDefault(values[i]) + 1;
        int[] keys = new int[counts.Count];
        counts.Keys.CopyTo(keys, 0);
        Array.Sort(keys);
        (int Key, int Count)[] result = new (int, int)[keys.Length];
        for (int i = 0; i < keys.Length; i++)
            result[i] = (keys[i], counts[keys[i]]);
        return result;
    }

    private static (int Key, int Count)[] LinqGroupOrder(List<int> values)
        => values.GroupBy(static value => value).OrderBy(static group => group.Key).Select(static group => (group.Key, group.Count())).ToArray();

    private static (int Key, int Count)[] ZLinqGroupOrder(List<int> values)
        => values.AsValueEnumerable().GroupBy(static value => value).OrderBy(static group => group.Key).Select(static group => (group.Key, group.Count())).ToArray();

    private static bool LoopBlightSupport((NumVector2 Position, float RadiusSq)[] supports, NumVector2 tower)
    {
        for (int i = 0; i < supports.Length; i++)
            if (NumVector2.DistanceSquared(tower, supports[i].Position) <= supports[i].RadiusSq)
                return true;
        return false;
    }

    private static bool LinqBlightSupport((NumVector2 Position, float RadiusSq)[] supports, NumVector2 tower)
        => supports.Any(support => NumVector2.DistanceSquared(tower, support.Position) <= support.RadiusSq);

    private static bool ZLinqBlightSupport((NumVector2 Position, float RadiusSq)[] supports, NumVector2 tower)
        => supports.AsValueEnumerable().Any(support => NumVector2.DistanceSquared(tower, support.Position) <= support.RadiusSq);

    private static string LinqNormalizeLetters(string value)
        => new(value.Where(static character => char.IsLetter(character)).ToArray());

    private static string ZLinqNormalizeLetters(string value)
        => new(value.AsValueEnumerable().Where(static character => char.IsLetter(character)).ToArray());

    private sealed class GrowingLabelCollection : IList<LabelSnapshot>, IReadOnlyList<LabelSnapshot>
    {
        private readonly List<LabelSnapshot> _values = [new LabelSnapshot(1, true)];
        private bool _expanded;

        public LabelSnapshot this[int index]
        {
            get
            {
                LabelSnapshot item = _values[index];
                if (!_expanded)
                {
                    _expanded = true;
                    _values.Add(new LabelSnapshot(2, true));
                }
                return item;
            }
            set => throw new NotSupportedException();
        }
        public int Count => _values.Count;
        public bool IsReadOnly => true;
        public IEnumerator<LabelSnapshot> GetEnumerator() => _values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public int IndexOf(LabelSnapshot item) => _values.IndexOf(item);
        public bool Contains(LabelSnapshot item) => _values.Contains(item);
        public void CopyTo(LabelSnapshot[] array, int arrayIndex) => _values.CopyTo(array, arrayIndex);
        public void Add(LabelSnapshot item) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public void Insert(int index, LabelSnapshot item) => throw new NotSupportedException();
        public bool Remove(LabelSnapshot item) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();
    }

    private sealed record LabelSnapshot(int Id, bool Valid);
    private sealed record EntitySnapshot(long Address);
    private sealed record SortSnapshot(int Key, int Order);
    private static class BenchmarkSink<T>
    {
        internal static T Value = default!;
    }
}
