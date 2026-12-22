namespace ClickIt.Tests.Features.Click;

[TestClass]
public sealed class PathKeyboardMovementTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_KeepCommonDirectionsDownAndReleaseOnlyChangedKeys()
    {
        List<string> events = [];
        var held = new HeldPathKeys(_ => false, key => events.Add($"down:{key}"), key => events.Add($"up:{key}"), () => true);
        var up = new MovementShortcut(0, Keys.W, Keys.None);
        var right = new MovementShortcut(3, Keys.D, Keys.None);
        var left = new MovementShortcut(1, Keys.A, Keys.None);
        held.Update(up, right).Should().BeTrue();
        held.Update(up, right).Should().BeTrue();
        held.Update(up, left).Should().BeTrue();
        held.Stop();
        events.Should().Equal("down:W", "down:D", "up:D", "down:A", "up:A", "up:W");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_ReleaseOnFocusLossWithoutAnotherPathUpdate()
    {
        using var released = new ManualResetEventSlim();
        bool focused = true;
        var held = new HeldPathKeys(_ => false, _ => { }, _ => released.Set(), () => Volatile.Read(ref focused));
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null).Should().BeTrue();
        Volatile.Write(ref focused, false);
        released.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue();
        held.Stop();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_ReleaseWhenTargetGuardChangesWithoutAnotherPathUpdate()
    {
        using var released = new ManualResetEventSlim();
        bool targetValid = true;
        var held = new HeldPathKeys(_ => false, _ => { }, _ => released.Set(), () => true);
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null,
            movementGuard: () => Volatile.Read(ref targetValid)).Should().BeTrue();
        Volatile.Write(ref targetValid, false);
        released.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue();
        held.Stop();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void HeldKeys_DoNotReleaseKeysAlreadyHeldByPlayer()
    {
        List<Keys> released = [];
        var held = new HeldPathKeys(key => key == Keys.ControlKey, _ => { }, released.Add, () => true);
        held.Update(new MovementShortcut(0, Keys.W, Keys.ControlKey), null).Should().BeTrue();
        held.Stop();
        released.Should().Equal(Keys.W);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_UnrefreshedCycleReleasesMovement()
    {
        List<Keys> released = [];
        var held = new HeldPathKeys(_ => false, _ => { }, released.Add, () => true);
        long revision = held.Revision;
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null).Should().BeTrue();
        held.StopIfUnchanged(revision);
        released.Should().BeEmpty();
        held.StopIfUnchanged(held.Revision);
        released.Should().Equal(Keys.W);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_ReleaseWhenPathUpdatesStop()
    {
        using var released = new ManualResetEventSlim();
        var held = new HeldPathKeys(_ => false, _ => { }, _ => released.Set(), () => true);
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null).Should().BeTrue();
        released.Wait(TimeSpan.FromSeconds(4)).Should().BeTrue();
        held.Stop();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void HeldKeys_ReleaseWhenSafetyCheckThrows()
    {
        using var released = new ManualResetEventSlim();
        var held = new HeldPathKeys(_ => false, _ => { }, _ => released.Set(), () => throw new InvalidOperationException());
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null).Should().BeTrue();
        released.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue();
        held.Stop();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void HeldKeys_ReleaseAlreadyPressedKeysWhenNextKeyPressFails()
    {
        List<Keys> released = [];
        var held = new HeldPathKeys(_ => false, key =>
        {
            if (key == Keys.D)
                throw new InvalidOperationException();
        }, released.Add, () => true);
        Action update = () => held.Update(new MovementShortcut(0, Keys.W, Keys.None), new MovementShortcut(3, Keys.D, Keys.None));
        update.Should().Throw<InvalidOperationException>();
        released.Should().Equal(Keys.D, Keys.W);
        held.Stop();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HeldKeys_CancellationInvalidatesPendingDispatch()
    {
        List<Keys> pressed = [];
        var held = new HeldPathKeys(_ => false, pressed.Add, _ => { }, () => true);
        long revision = held.Revision;
        held.Stop();
        held.Update(new MovementShortcut(0, Keys.W, Keys.None), null, revision).Should().BeFalse();
        pressed.Should().BeEmpty();
    }

    private static readonly MovementShortcut[] Bindings =
    [
        new(0, Keys.W, Keys.None), new(1, Keys.A, Keys.None),
        new(2, Keys.S, Keys.None), new(3, Keys.D, Keys.None)
    ];

    [TestMethod]
    [TestCategory("Boundary")]
    public void Bindings_EnumerateCustomReadOnlyLists()
    {
        var shortcuts = new EnumeratorOnlyReadOnlyList<MovementShortcut>(Bindings);

        PathKeyboardMovement.ResolveBindings(shortcuts, out var bindings).Should().Be(PathMovementMode.Keyboard);
        bindings.Right.Key.Should().Be(Keys.D);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void Bindings_RequireMoveUpForKeyboardModeAndAllFourValidKeys()
    {
        PathKeyboardMovement.ResolveBindings([], out _).Should().Be(PathMovementMode.Click);
        PathKeyboardMovement.ResolveBindings(Bindings[..3], out _).Should().Be(PathMovementMode.Unreadable);
        PathKeyboardMovement.ResolveBindings(Bindings, out var bindings).Should().Be(PathMovementMode.Keyboard);
        bindings.Left.Key.Should().Be(Keys.A);
        var duplicate = Bindings.ToArray();
        duplicate[3] = duplicate[3] with { Key = Keys.W };
        PathKeyboardMovement.ResolveBindings(duplicate, out _).Should().Be(PathMovementMode.Unreadable);
        MovementShortcut[] duplicateUsage = [.. Bindings, Bindings[0]];
        PathKeyboardMovement.ResolveBindings(duplicateUsage, out _).Should().Be(PathMovementMode.Unreadable);
    }

    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow(0f, -20f, Keys.W, Keys.None)]
    [DataRow(-20f, 0f, Keys.A, Keys.None)]
    [DataRow(0f, 20f, Keys.S, Keys.None)]
    [DataRow(20f, 0f, Keys.D, Keys.None)]
    [DataRow(20f, -20f, Keys.W, Keys.D)]
    public void ScreenPath_SelectsCorrespondingKeys(float x, float y, Keys expectedFirst, Keys expectedSecond)
    {
        PathKeyboardMovement.ResolveBindings(Bindings, out var bindings);
        var path = new[] { new Vector2(100, 100), new Vector2(100 + x, 100 + y) };
        PathKeyboardMovement.TrySelectKeys(path, bindings, out var first, out var second).Should().BeTrue();
        first.Key.Should().Be(expectedFirst);
        (second?.Key ?? Keys.None).Should().Be(expectedSecond);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ScreenPath_RejectsMissingAndNonFiniteDirections()
    {
        PathKeyboardMovement.ResolveBindings(Bindings, out var bindings);
        PathKeyboardMovement.TrySelectKeys([], bindings, out _, out _).Should().BeFalse();
        PathKeyboardMovement.TrySelectKeys([new Vector2(0, 0), new Vector2(float.NaN, 1)], bindings, out _, out _).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ScreenPath_ShortLeadingSegmentDoesNotCutAcrossTurn()
    {
        PathKeyboardMovement.ResolveBindings(Bindings, out var bindings);
        Vector2[] path = [new(0, 0), new(1, 0), new(1, 4), new(1, 8)];

        PathKeyboardMovement.TrySelectKeys(path, bindings, out var first, out var second).Should().BeTrue();
        first.Key.Should().Be(Keys.D);
        second.Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ScreenPath_SkipsCoincidentPointsBeforeSelectingDirection()
    {
        PathKeyboardMovement.ResolveBindings(Bindings, out var bindings);
        Vector2[] path = [new(10, 10), new(10, 10), new(10, 9), new(12, 9)];

        PathKeyboardMovement.TrySelectKeys(path, bindings, out var first, out var second).Should().BeTrue();
        first.Key.Should().Be(Keys.W);
        second.Should().BeNull();
    }
}
