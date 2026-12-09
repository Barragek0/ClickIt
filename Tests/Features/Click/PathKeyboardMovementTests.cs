namespace ClickIt.Tests.Features.Click;

[TestClass]
public sealed class PathKeyboardMovementTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void Pulse_StopsWhenMovementIsDisabledAtDispatch()
    {
        var settings = new ClickItSettings();
        bool movementEnabled = true;
        var input = new InputHandler(settings)
        {
            DispatchInput = action => { movementEnabled = false; action(); return true; }
        };

        PathKeyboardMovement.TryPulse(input, null!, new MovementShortcut(0, Keys.W, Keys.None), null,
            () => true, () => movementEnabled).Should().BeFalse();
    }

    private static readonly MovementShortcut[] Bindings =
    [
        new(0, Keys.W, Keys.None), new(1, Keys.A, Keys.None),
        new(2, Keys.S, Keys.None), new(3, Keys.D, Keys.None)
    ];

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
