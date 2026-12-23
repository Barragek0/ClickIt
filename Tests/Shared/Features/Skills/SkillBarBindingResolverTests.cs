namespace ClickIt.Tests.Features.Skills
{
    [TestClass]
    public class SkillBarBindingResolverTests
    {
        [TestCleanup]
        public void TestCleanup()
            => SkillBarBindingResolver.ClearThreadSkillBarEntriesBuffer();

        [TestMethod]
        public void TryFindReadyMovementSkillBinding_UsesChildPathFallback_ForKeyResolution()
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[]
                {
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "spark"
                        },
                        KeyText = "W"
                    },
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "shield_charge"
                        },
                        Children = BuildKeyPath("Q")
                    }
                }
            };

            bool resolved = SkillBarBindingResolver.TryFindReadyMovementSkillBinding(skillBar, out SkillBinding binding, out string diagnostic);

            resolved.Should().BeTrue();
            binding.BoundKey.Should().Be(Keys.Q);
            binding.InternalName.Should().Be("shield_charge");
            binding.Entry.Should().NotBeNull();
            diagnostic.Should().Contain("shield_charge").And.Contain("Q");
            SkillBarBindingResolver.GetThreadSkillBarEntriesBuffer(16).Should().BeEmpty();
        }

        [TestMethod]
        public void TryFindReadyMovementSkillBinding_ReturnsDiagnosticSummary_WhenNoEntryQualifies()
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[]
                {
                    null,
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "spark"
                        },
                        KeyText = "W"
                    },
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "leap_slam",
                            IsOnCooldown = true
                        },
                        KeyText = "Q"
                    },
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "shield_charge"
                        },
                        KeyText = "RMB"
                    },
                    new FakeSkillEntry
                    {
                        Skill = new FakeSkill
                        {
                            InternalName = "frostblink"
                        }
                    }
                }
            };

            bool resolved = SkillBarBindingResolver.TryFindReadyMovementSkillBinding(skillBar, out SkillBinding binding, out string diagnostic);

            resolved.Should().BeFalse();
            binding.BoundKey.Should().Be(Keys.None);
            binding.InternalName.Should().BeNull();
            diagnostic.Should().Contain("entries=5");
            diagnostic.Should().Contain("null=1");
            diagnostic.Should().Contain("nonMatching=1");
            diagnostic.Should().Contain("onCooldown=1");
            diagnostic.Should().Contain("missingKeyText=1");
            diagnostic.Should().Contain("unsupportedOrMouseKey=1");
            SkillBarBindingResolver.GetThreadSkillBarEntriesBuffer(16).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void TryFindReadySkillBinding_MatchesFlameLinkAndIgnoresOtherSkills()
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[]
                {
                    new FakeSkillEntry { Skill = new FakeSkill { InternalName = "spark" }, KeyText = "Q" },
                    new FakeSkillEntry { Skill = new FakeSkill { InternalName = "flame_link" }, KeyText = "E" }
                }
            };

            bool resolved = SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, "flame_link", out SkillBinding binding, out string diagnostic);

            resolved.Should().BeTrue();
            binding.BoundKey.Should().Be(Keys.E);
            binding.InternalName.Should().Be("flame_link");
            diagnostic.Should().Contain("flame_link");
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void TryFindReadySkillBinding_FindsContingencyPlan()
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[] { new FakeSkillEntry { Skill = new FakeSkill { InternalName = "contingency_plan" }, KeyText = "Q" } }
            };
            SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, "contingency_plan", out SkillBinding binding, out _).Should().BeTrue();
            binding.BoundKey.Should().Be(Keys.Q);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("call_mercenary")]
        [DataRow("convocation")]
        public void TryFindReadySkillBinding_FindsCooldownSkillsAndRejectsCooldown(string name)
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[] { new FakeSkillEntry { Skill = new FakeSkill { InternalName = name }, KeyText = "Q" } }
            };
            SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, name, out SkillBinding binding, out _).Should().BeTrue();
            binding.BoundKey.Should().Be(Keys.Q);
            skillBar = new FakeSkillBar { Skills = new object?[] { new FakeSkillEntry { Skill = new FakeSkill { InternalName = name, IsOnCooldown = true }, KeyText = "Q" } } };
            SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, name, out _, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryFindReadySkillBinding_UsesProvidedSlotBindingInsteadOfSkillBarText()
        {
            var skillBar = new FakeSkillBar
            {
                Skills = new object?[] { new FakeSkillEntry { Skill = new FakeSkill { InternalName = "contingency_plan" }, KeyText = "Q" } }
            };
            SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, "contingency_plan", out SkillBinding binding, out _,
                (_, index) => (index == 0, Keys.D2, "WASD slot 1")).Should().BeTrue();
            binding.BoundKey.Should().Be(Keys.D2);
            SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, "contingency_plan", out _, out string diagnostic,
                (_, _) => (false, Keys.None, "binding unavailable")).Should().BeFalse();
            diagnostic.Should().Contain("binding unavailable");
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("WASD_ACTION_KEYS", 4, 50)]
        [DataRow("ACTION_KEYS", 4, 87)]
        public void PoE2ActionBindings_UseTheActiveInputProfileAndZeroBasedSkillSlot(string section, int slot, int expectedKey)
        {
            string[] config = ["[ACTION_KEYS]", "use_bound_skill5=87", "[WASD_ACTION_KEYS]", "use_bound_skill5=50"];
            PoE2SkillBindingConfig.TryResolveBinding(config, section, slot, out Keys key).Should().BeTrue();
            ((int)key).Should().Be(expectedKey);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void PoE2ActionBindings_SupportCtrlAndRejectMissingAmbiguousUnknownAndMouseBindings()
        {
            PoE2SkillBindingConfig.TryResolveBinding(["[ACTION_KEYS]", "use_bound_skill5=1"], "ACTION_KEYS", 4, out _).Should().BeFalse();
            PoE2SkillBindingConfig.TryResolveBinding(["[ACTION_KEYS]", "use_bound_skill5=81 2"], "ACTION_KEYS", 4, out Keys modified).Should().BeTrue();
            modified.Should().Be(Keys.Control | Keys.Q);
            PoE2SkillBindingConfig.TryResolveBinding(["[ACTION_KEYS]", "use_bound_skill5=81 8"], "ACTION_KEYS", 4, out _).Should().BeFalse();
            PoE2SkillBindingConfig.TryResolveBinding(["[ACTION_KEYS]", "use_bound_skill5=81", "use_bound_skill5=87"], "ACTION_KEYS", 4, out _).Should().BeFalse();
            PoE2SkillBindingConfig.TryResolveBinding(["[ACTION_KEYS]", "use_bound_skill4=81"], "ACTION_KEYS", 4, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void TryMapKeyTextToKeys_PreservesSupportedModifiers()
        {
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl + Shift + Q", out Keys chord).Should().BeTrue();
            chord.Should().Be(Keys.Control | Keys.Shift | Keys.Q);
            SkillBarBindingResolver.TryMapKeyTextToKeys("Alt+F5", out Keys alt).Should().BeTrue();
            alt.Should().Be(Keys.Alt | Keys.F5);
            SkillBarBindingResolver.TryMapKeyTextToKeys("Win+Q", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl++Q", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl+Ctrl+Q", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl+Shift", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl+RMB", out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void TryMapKeyTextToKeys_ParsesKeyboardBinds_AndRejectsMouseOnlyBinds()
        {
            SkillBarBindingResolver.TryMapKeyTextToKeys("Q", out Keys q).Should().BeTrue();
            q.Should().Be(Keys.Q);

            SkillBarBindingResolver.TryMapKeyTextToKeys("F5", out Keys f5).Should().BeTrue();
            f5.Should().Be(Keys.F5);

            SkillBarBindingResolver.TryMapKeyTextToKeys("RMB", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("RButton", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("Ctrl+LButton", out _).Should().BeFalse();
            SkillBarBindingResolver.TryMapKeyTextToKeys("98, 1024", out _).Should().BeFalse();
        }

        [TestMethod]
        public void TryResolveSkillRuntimeState_ReadsNestedSkillObject()
        {
            var entry = new FakeSkillEntry
            {
                Skill = new FakeSkill
                {
                    IsUsing = true,
                    AllowedToCast = false,
                    CanBeUsed = false
                }
            };

            bool resolved = SkillBarBindingResolver.TryResolveSkillRuntimeState(entry, out bool isUsing, out bool? allowedToCast, out bool? canBeUsed);

            resolved.Should().BeTrue();
            isUsing.Should().BeTrue();
            allowedToCast.Should().BeFalse();
            canBeUsed.Should().BeFalse();
        }

        private static ArrayList BuildKeyPath(string keyText)
        {
            var level3 = new FakeNode
            {
                Children = new ArrayList
                {
                    new FakeNode(),
                    new FakeNode
                    {
                        Text = keyText
                    }
                }
            };
            var level2 = new FakeNode
            {
                Children = new ArrayList { level3 }
            };
            var level1 = new FakeNode
            {
                Children = new ArrayList { level2 }
            };

            return new ArrayList { level1 };
        }

        public sealed class FakeSkillBar
        {
            public object? Skills { get; init; }
        }

        public sealed class FakeSkillEntry
        {
            public FakeSkill? Skill { get; init; }
            public string? KeyText { get; init; }
            public IList Children { get; init; } = new ArrayList();
        }

        public sealed class FakeSkill
        {
            public string? InternalName { get; init; }
            public bool IsOnCooldown { get; init; }
            public bool IsUsing { get; init; }
            public bool AllowedToCast { get; init; }
            public bool CanBeUsed { get; init; }
        }

        public sealed class FakeNode
        {
            public string? Text { get; init; }
            public IList Children { get; init; } = new ArrayList();
        }
    }
}
