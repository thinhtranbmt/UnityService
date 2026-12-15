using NUnit.Framework;
using UnityService.Editor;

namespace UnityService.Tests
{
    public class ResolverCleanerTests
    {
        const string Gradle =
@"dependencies {
    implementation fileTree(dir: 'libs', include: ['*.jar'])
// Android Resolver Dependencies Start
    implementation 'com.facebook.android:facebook-core:[19.0.0,20)' // Assets/FacebookSDK/Plugins/Editor/Dependencies.xml:5
    implementation 'com.google.firebase:firebase-analytics:24.0.0' // Packages/com.google.firebase.analytics/Firebase/Editor/AnalyticsDependencies.xml:12
    implementation 'com.example:no-comment:1.0'
// Android Resolver Dependencies End
    implementation 'com.google.firebase:firebase-analytics:1.0' // Packages/com.google.firebase.analytics/x.xml:1
}";

        [Test]
        public void Clean_RemovesLinesFromMissingSources_InsideResolverBlocksOnly()
        {
            var r = ResolverCleaner.Clean(Gradle, src => src.StartsWith("Assets/FacebookSDK"));
            StringAssert.Contains("facebook-core", r);
            StringAssert.DoesNotContain("firebase-analytics:24.0.0", r);
            StringAssert.Contains("no-comment", r);
            StringAssert.Contains("firebase-analytics:1.0", r); // outside markers: user's own line, untouched
            StringAssert.Contains("// Android Resolver Dependencies End", r);
        }

        [Test]
        public void Clean_AllSourcesPresent_Unchanged() =>
            Assert.AreEqual(Gradle, ResolverCleaner.Clean(Gradle, _ => true));

        [Test]
        public void Clean_HashCommentBlocks()
        {
            var props = "a=1\n# Android Resolver Properties Start\nandroid.useAndroidX=true // Packages/com.google.firebase.app/x.xml:3\n# Android Resolver Properties End\n";
            Assert.AreEqual(props, ResolverCleaner.Clean(props, _ => false), "properties lines have no source comment format → kept");
        }

        [Test]
        public void Clean_MultiSourceLine_RemovedOnlyWhenAllSourcesMissing()
        {
            var text = "// Android Resolver Repos Start\n            url (x) // Packages/com.google.firebase.app/a.xml:21, Packages/com.google.firebase.analytics/b.xml:17\n// Android Resolver Repos End";
            StringAssert.Contains("url (x)", ResolverCleaner.Clean(text, s => s.Contains("analytics")));
            StringAssert.DoesNotContain("url (x)", ResolverCleaner.Clean(text, _ => false));
        }

        [Test]
        public void Clean_RemovesMavenBlockLeftEmpty()
        {
            var text = "// Android Resolver Repos Start\n        def unityProjectPath = x\n        maven {\n            url (unityProjectPath + \"/Assets/GeneratedLocalRepo/Firebase/m2repository\") // Packages/com.google.firebase.app/a.xml:21\n        }\n        maven {\n            url \"https://maven.google.com/\" // Assets/FacebookSDK/Plugins/Editor/Dependencies.xml:4\n        }\n        mavenLocal()\n// Android Resolver Repos End";
            var r = ResolverCleaner.Clean(text, s => s.StartsWith("Assets/FacebookSDK"));
            StringAssert.DoesNotContain("GeneratedLocalRepo", r);
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(r, @"maven \{").Count);
            StringAssert.Contains("maven.google.com", r);
            StringAssert.Contains("mavenLocal()", r);
        }

        [Test]
        public void Clean_AlreadyEmptyMavenBlock_Removed() =>
            StringAssert.DoesNotContain("maven {", ResolverCleaner.Clean("// Android Resolver Repos Start\n        maven {\n        }\n// Android Resolver Repos End", _ => true));

        [Test]
        public void SourceOf_ParsesTrailingComment() =>
            Assert.AreEqual("Packages/com.google.firebase.app/Firebase/Editor/AppDependencies.xml",
                ResolverCleaner.SourceOf("    implementation 'x:y:1' // Packages/com.google.firebase.app/Firebase/Editor/AppDependencies.xml:21"));
    }
}
