// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace osu.Game.Architecture.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ArchitectureGuardTests
    {
        private const string baseline_header = "# format: <key> # TASK-xx-xx <reason>\n";

        [Test]
        public void TestRepositoryProjectReferencesAreAllowlisted()
        {
            string root = ArchitecturePaths.FindRepositoryRoot();
            string baselines = Path.Combine(root, "osu.Game.Architecture.Tests", "Baselines");

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(
                root,
                Path.Combine(baselines, "project-references.txt"),
                Path.Combine(baselines, "temporary-exceptions.txt"));

            ArchitectureAssertions.AssertClean(violations);
        }

        [Test]
        public void TestNewProjectReferenceIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("App/App.csproj", projectReference("../Lib/Lib.csproj"));
            repository.Write("Lib/Lib.csproj", emptyProject());
            string baseline = repository.Write("baselines/project-references.txt", baseline_header);
            string temporary = repository.Write("baselines/temporary-exceptions.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(repository.Root, baseline, temporary);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(ProjectReferenceGuard.RULE));
            Assert.That(violation.Location, Is.EqualTo("App/App.csproj"));
            Assert.That(violation.Message, Does.Contain("Lib/Lib.csproj"));
            Assert.That(violation.Message, Does.Contain("not allowlisted"));
        }

        [Test]
        public void TestAllowlistedProjectReferenceIsAccepted()
        {
            using var repository = new TemporaryRepository();
            repository.Write("App/App.csproj", projectReference("../Lib/Lib.csproj"));
            repository.Write("Lib/Lib.csproj", emptyProject());
            string baseline = repository.Write("baselines/project-references.txt",
                baseline_header + "App/App.csproj -> Lib/Lib.csproj # TASK-03-01 fixture edge\n");
            string temporary = repository.Write("baselines/temporary-exceptions.txt", baseline_header);

            ArchitectureAssertions.AssertClean(ProjectReferenceGuard.Check(repository.Root, baseline, temporary));
        }

        [Test]
        public void TestStaleProjectReferenceAllowlistEntryIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("App/App.csproj", emptyProject());
            string baseline = repository.Write("baselines/project-references.txt",
                baseline_header + "App/App.csproj -> Ghost/Ghost.csproj # TASK-03-01 stale edge\n");
            string temporary = repository.Write("baselines/temporary-exceptions.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(repository.Root, baseline, temporary);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(ProjectReferenceGuard.RULE));
            Assert.That(violation.Message, Does.Contain("stale"));
            Assert.That(violation.Location, Does.Contain("project-references.txt:"));
        }

        [Test]
        public void TestProjectReferenceAllowlistRequiresTaskAndReason()
        {
            using var repository = new TemporaryRepository();
            repository.Write("App/App.csproj", projectReference("../Lib/Lib.csproj"));
            repository.Write("Lib/Lib.csproj", emptyProject());
            string baseline = repository.Write("baselines/project-references.txt",
                baseline_header + "App/App.csproj -> Lib/Lib.csproj # existing debt\n");
            string temporary = repository.Write("baselines/temporary-exceptions.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(repository.Root, baseline, temporary);

            Assert.That(violations.Any(v => v.Message.Contains("must reference a roadmap task")), Is.True);
        }

        [Test]
        public void TestApiRulesetDependencyIsReportedWithoutTemporaryException()
        {
            using var repository = createApiRulesetRepository(out string baseline, out string temporary);

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(repository.Root, baseline, temporary);

            Assert.That(violations.Any(v => v.Rule == ProjectReferenceGuard.API_RULESET_RULE
                                            && v.Location == "osu.Game.API/osu.Game.API.csproj"
                                            && v.Message.Contains("Rulesets.Osu")), Is.True);
        }

        [Test]
        public void TestAllowlistedApiRulesetDependencyIsAccepted()
        {
            using var repository = createApiRulesetRepository(out string baseline, out string temporary);
            File.WriteAllText(temporary, baseline_header + ProjectReferenceGuard.API_RULESET_EDGE + " # TASK-03-02 fixture temporary exception\n");

            ArchitectureAssertions.AssertClean(ProjectReferenceGuard.Check(repository.Root, baseline, temporary));
        }

        [Test]
        public void TestApiRulesetTemporaryExceptionMustUseCorrectTask()
        {
            using var repository = createApiRulesetRepository(out string baseline, out string temporary);
            File.WriteAllText(temporary, baseline_header + ProjectReferenceGuard.API_RULESET_EDGE + " # TASK-03-03 wrong task\n");

            IReadOnlyList<ArchitectureViolation> violations = ProjectReferenceGuard.Check(repository.Root, baseline, temporary);

            Assert.That(violations.Any(v => v.Rule == ProjectReferenceGuard.API_RULESET_RULE
                                            && v.Message.Contains("must reference TASK-03-02")), Is.True);
        }

        [Test]
        public void TestRuntimeApiHasNoUnallowlistedUiImports()
        {
            string root = ArchitecturePaths.FindRepositoryRoot();
            string baseline = Path.Combine(root, "osu.Game.Architecture.Tests", "Baselines", "runtime-api-ui-allowlist.txt");

            ArchitectureAssertions.AssertClean(RuntimeUiGuard.Check(root, baseline));
        }

        [Test]
        public void TestNewUiImportInRuntimeApiIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/NewUi.cs", "using osu.Framework.Graphics;\nnamespace osu.Game.API;\npublic class NewUi { }\n");
            string baseline = repository.Write("baselines/runtime-api-ui-allowlist.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = RuntimeUiGuard.Check(repository.Root, baseline);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(RuntimeUiGuard.RULE));
            Assert.That(violation.Location, Is.EqualTo("osu.Game.API/NewUi.cs"));
            Assert.That(violation.Message, Does.Contain("osu.Framework.Graphics"));
        }

        [Test]
        public void TestAllowlistedUiImportInRuntimeApiIsAccepted()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/LegacyUi.cs", "using osu.Game.Overlays;\nnamespace osu.Game.API;\npublic class LegacyUi { }\n");
            string baseline = repository.Write("baselines/runtime-api-ui-allowlist.txt",
                baseline_header + "osu.Game.API/LegacyUi.cs # TASK-03-03 fixture debt\n");

            ArchitectureAssertions.AssertClean(RuntimeUiGuard.Check(repository.Root, baseline));
        }

        [Test]
        public void TestGlobalAliasUiImportInRuntimeApiIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/NewUi.cs", "global using Ui = osu.Game.Graphics.Sprites;\nnamespace osu.Game.API;\npublic class NewUi { }\n");
            string baseline = repository.Write("baselines/runtime-api-ui-allowlist.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = RuntimeUiGuard.Check(repository.Root, baseline);

            Assert.That(violations.Single().Message, Does.Contain("osu.Game.Graphics.Sprites"));
        }

        [Test]
        public void TestStaleRuntimeUiAllowlistEntryIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/Clean.cs", "namespace osu.Game.API;\npublic class Clean { }\n");
            string baseline = repository.Write("baselines/runtime-api-ui-allowlist.txt",
                baseline_header + "osu.Game.API/Clean.cs # TASK-03-03 stale entry\n");

            IReadOnlyList<ArchitectureViolation> violations = RuntimeUiGuard.Check(repository.Root, baseline);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(RuntimeUiGuard.RULE));
            Assert.That(violation.Message, Does.Contain("stale"));
        }

        [Test]
        public void TestRepositoryStaticRegistriesAreAllowlisted()
        {
            string root = ArchitecturePaths.FindRepositoryRoot();
            string baseline = Path.Combine(root, "osu.Game.Architecture.Tests", "Baselines", "static-registries-allowlist.txt");

            ArchitectureAssertions.AssertClean(StaticRegistryGuard.Check(root, baseline));
        }

        [Test]
        public void TestNewStaticCollectionRegistryIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/NewRegistry.cs",
                "using System.Collections.Generic;\nnamespace osu.Game.API;\npublic class NewRegistry\n{\n    private static readonly Dictionary<string, int> entries = new Dictionary<string, int>();\n}\n");
            string baseline = repository.Write("baselines/static-registries-allowlist.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = StaticRegistryGuard.Check(repository.Root, baseline);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(StaticRegistryGuard.RULE));
            Assert.That(violation.Location, Does.StartWith("osu.Game.API/NewRegistry.cs:"));
            Assert.That(violation.Message, Does.Contain("entries"));
            Assert.That(violation.Message, Does.Contain("Dictionary"));
        }

        [Test]
        public void TestNewStaticEventRegistryIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.Auth/NewEvents.cs",
                "using System;\nnamespace osu.Game.Auth;\npublic static class NewEvents\n{\n    public static event Action? Changed;\n}\n");
            string baseline = repository.Write("baselines/static-registries-allowlist.txt", baseline_header);

            IReadOnlyList<ArchitectureViolation> violations = StaticRegistryGuard.Check(repository.Root, baseline);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(StaticRegistryGuard.RULE));
            Assert.That(violation.Message, Does.Contain("Changed"));
            Assert.That(violation.Message, Does.Contain("event"));
        }

        [Test]
        public void TestAllowlistedStaticRegistryIsAccepted()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/LegacyRegistry.cs",
                "using System.Collections.Generic;\nnamespace osu.Game.API;\npublic class LegacyRegistry\n{\n    private static readonly List<string> entries = new List<string>();\n}\n");
            string baseline = repository.Write("baselines/static-registries-allowlist.txt",
                baseline_header + "osu.Game.API/LegacyRegistry.cs :: entries # TASK-03-06 fixture debt\n");

            ArchitectureAssertions.AssertClean(StaticRegistryGuard.Check(repository.Root, baseline));
        }

        [Test]
        public void TestNonRegistryStaticMembersAreIgnored()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/Helpers.cs",
                "using System.Collections.Generic;\nusing System.Collections.Immutable;\nnamespace osu.Game.API;\n"
                + "public class Helpers\n{\n"
                + "    private readonly Dictionary<string, int> instance = new Dictionary<string, int>();\n"
                + "    private static readonly string[] names = { \"a\" };\n"
                + "    private static readonly ImmutableList<int> immutable = ImmutableList<int>.Empty;\n"
                + "    public static List<int> Build() => new List<int>();\n"
                + "    private static void Handle(List<int> values) { }\n"
                + "}\n");
            string baseline = repository.Write("baselines/static-registries-allowlist.txt", baseline_header);

            ArchitectureAssertions.AssertClean(StaticRegistryGuard.Check(repository.Root, baseline));
        }

        [Test]
        public void TestStaleStaticRegistryAllowlistEntryIsReported()
        {
            using var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/Clean.cs", "namespace osu.Game.API;\npublic class Clean { }\n");
            string baseline = repository.Write("baselines/static-registries-allowlist.txt",
                baseline_header + "osu.Game.API/Clean.cs :: removed # TASK-03-06 stale entry\n");

            IReadOnlyList<ArchitectureViolation> violations = StaticRegistryGuard.Check(repository.Root, baseline);
            ArchitectureViolation violation = violations.Single();

            Assert.That(violation.Rule, Is.EqualTo(StaticRegistryGuard.RULE));
            Assert.That(violation.Message, Does.Contain("stale"));
        }

        private static TemporaryRepository createApiRulesetRepository(out string baseline, out string temporary)
        {
            var repository = new TemporaryRepository();
            repository.Write("osu.Game.API/osu.Game.API.csproj", projectReference("../osu.Game.Rulesets.Osu/osu.Game.Rulesets.Osu.csproj"));
            repository.Write("osu.Game.Rulesets.Osu/osu.Game.Rulesets.Osu.csproj", emptyProject());
            baseline = repository.Write("baselines/project-references.txt", baseline_header);
            temporary = repository.Write("baselines/temporary-exceptions.txt", baseline_header);
            return repository;
        }

        private static string emptyProject() => "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n";

        private static string projectReference(string include)
            => $"<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"{include}\" /></ItemGroup></Project>\n";

        private sealed class TemporaryRepository : IDisposable
        {
            public string Root { get; } = Path.Combine(Path.GetTempPath(), "osu-oss-architecture-tests", Guid.NewGuid().ToString("N"));

            public TemporaryRepository()
            {
                Directory.CreateDirectory(Root);
            }

            public string Write(string relativePath, string content)
            {
                string path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, content);
                return path;
            }

            public void Dispose()
            {
                try
                {
                    if (Directory.Exists(Root))
                        Directory.Delete(Root, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
