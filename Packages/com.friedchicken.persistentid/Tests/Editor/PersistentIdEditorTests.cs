using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FriedChicken.PersistentIds.Editor.Tests
{
    public class PersistentIdEditorTests
    {
        const string Folder = "Assets/PersistentIdTests";
        const string PrefabPath = Folder + "/Enemy.prefab";

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(Folder);
            AssetDatabase.CreateFolder("Assets", "PersistentIdTests");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [TearDown]
        public void TearDown()
        {
            StageUtility.GoToMainStage();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            AssetDatabase.DeleteAsset(Folder);
        }

        // Changes are published, and imported prefabs fixed, in the next editor updates.
        static IEnumerator Settle()
        {
            for (int i = 0; i < 5; i++) yield return null;
            var limit = EditorApplication.timeSinceStartup + 30;
            while (PersistentIdGenerator.HasPendingPrefabs && EditorApplication.timeSinceStartup < limit) yield return null;
            Assert.IsFalse(PersistentIdGenerator.HasPendingPrefabs, "imported prefabs were not processed");
        }

        static PersistentId Make(string name = "object", Transform parent = null)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "create");
            go.transform.SetParent(parent);
            return Undo.AddComponent<PersistentId>(go);
        }

        static GameObject Duplicate(GameObject original)
        {
            Selection.activeGameObject = original;
            Unsupported.DuplicateGameObjectsUsingPasteboard();
            return Selection.activeGameObject;
        }

        static GameObject SavePrefab(GameObject go) =>
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, PrefabPath, InteractionMode.AutomatedAction);

        static PersistentId[] InAsset() =>
            AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentsInChildren<PersistentId>(true);

        [UnityTest]
        public IEnumerator AddingGeneratesAnId_AndTheCopyGetsAnother()
        {
            var original = Make();
            yield return Settle();
            var id = original.Id;
            Assert.That(id, Does.Match("^[0-9a-f]{32}$"));

            var copy = Duplicate(original.gameObject);
            Assert.AreNotSame(original.gameObject, copy);
            copy.transform.SetAsFirstSibling(); // the order must not matter
            yield return Settle();
            Assert.AreEqual(id, original.Id);
            Assert.AreNotEqual(id, copy.GetComponent<PersistentId>().Id);
            Assert.IsNotEmpty(copy.GetComponent<PersistentId>().Id);
        }

        [UnityTest]
        public IEnumerator PastingValues_KeepsTheOwnId()
        {
            var first = Make();
            var second = Make();
            yield return Settle();
            var id = second.Id;

            UnityEditorInternal.ComponentUtility.CopyComponent(first);
            UnityEditorInternal.ComponentUtility.PasteComponentValues(second);
            yield return Settle();
            Assert.AreEqual(id, second.Id);
        }

        [UnityTest]
        public IEnumerator Prefab_HasNoId_AndEachInstanceHasItsOwn()
        {
            var original = Make();
            var child = Make("child", original.transform);
            yield return Settle();
            var id = original.Id;
            var childId = child.Id;

            SavePrefab(original.gameObject);
            yield return Settle();
            Assert.That(InAsset().Select(i => i.Id), Is.All.Empty);
            Assert.AreEqual(id, original.Id, "becoming a prefab must not change the ID");
            Assert.AreEqual(childId, child.Id);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(InAsset()[0].gameObject);
            Undo.RegisterCreatedObjectUndo(instance, "create");
            yield return Settle();
            var all = instance.GetComponentsInChildren<PersistentId>().Select(i => i.Id).Append(id).Append(childId).ToList();
            Assert.That(all, Is.Unique);
            Assert.That(all, Has.None.Empty);
        }

        [UnityTest]
        public IEnumerator ApplyingOrReverting_KeepsTheId([Values] InteractionMode mode)
        {
            var item = Make();
            yield return Settle();
            var id = item.Id;
            SavePrefab(item.gameObject);
            yield return Settle();

            PrefabUtility.ApplyPrefabInstance(item.gameObject, mode);
            yield return Settle();
            Assert.AreEqual(id, item.Id);
            Assert.IsEmpty(InAsset()[0].Id);

            PrefabUtility.RevertPrefabInstance(item.gameObject, mode);
            yield return Settle();
            Assert.AreEqual(id, item.Id);

            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Folder + "/Scene.unity");
            var reopened = EditorSceneManager.OpenScene(Folder + "/Scene.unity");
            Assert.AreEqual(id, PersistentIdGenerator.In(reopened).Single().Id);
        }

        [UnityTest]
        public IEnumerator PrefabChildren_KeepTheirKeys_AndACopyGetsAnother()
        {
            var root = Make();
            Make("child", root.transform);
            SavePrefab(root.gameObject);
            yield return Settle();
            var key = InAsset()[1].localKey;
            Assert.That(key, Does.Match("^k[A-Za-z0-9]{8}$"));

            var stage = PrefabStageUtility.OpenPrefab(PrefabPath);
            var child = stage.prefabContentsRoot.transform.GetChild(0).gameObject;
            var copy = Duplicate(child);
            copy.transform.SetAsFirstSibling();
            child.name = "renamed";
            yield return Settle();
            Assert.AreEqual(key, child.GetComponent<PersistentId>().localKey);
            var copyKey = copy.GetComponent<PersistentId>().localKey;
            Assert.That(copyKey, Does.StartWith("k"));
            Assert.AreNotEqual(key, copyKey);

            PrefabUtility.SaveAsPrefabAsset(stage.prefabContentsRoot, PrefabPath);
            yield return Settle();
            Assert.That(InAsset().Skip(1).Select(i => i.localKey), Is.EqualTo(new[] { copyKey, key }));
            Assert.That(InAsset().Select(i => i.Id), Is.All.Empty);
        }

        [UnityTest]
        public IEnumerator NewPrefabChild_GetsAnIdWhenAClosedSceneIsOpened()
        {
            var root = Make();
            SavePrefab(root.gameObject);
            yield return Settle();
            var id = root.Id;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Folder + "/Scene.unity");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            using (var contents = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
                new GameObject("child").AddComponent<PersistentId>().transform.SetParent(contents.prefabContentsRoot.transform);
            yield return Settle();
            Assert.That(PersistentIdChecker.Check(new[] { Folder + "/Scene.unity" }).Single().message, Does.Contain("child' in").And.Contain("has no ID"));

            var all = PersistentIdGenerator.In(EditorSceneManager.OpenScene(Folder + "/Scene.unity")).ToList();
            Assert.AreEqual(id, all[0].Id);
            Assert.IsNotEmpty(all[1].Id);
        }

        [UnityTest]
        public IEnumerator Checker_ReportsIdsRepeatedBetweenScenes_WithoutChangingThem()
        {
            const string a = Folder + "/A.unity", b = Folder + "/B.unity";
            Make("chest");
            yield return Settle();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), a);
            Assert.IsEmpty(PersistentIdChecker.Check(new[] { a }));

            AssetDatabase.CopyAsset(a, b);
            var problem = PersistentIdChecker.Check(new[] { a, b }).Single();
            Assert.That(problem.message, Does.Contain($"'chest' in {b} has the same ID as 'chest' in {a}"));
            Assert.AreEqual(b, problem.path);

            EditorSceneManager.OpenScene(b, OpenSceneMode.Additive);
            yield return Settle();
            PersistentIdGenerator.SettleScenes();
            Assert.AreEqual(PersistentIdGenerator.In(SceneManager.GetSceneByPath(a)).Single().Id,
                PersistentIdGenerator.In(SceneManager.GetSceneByPath(b)).Single().Id);
        }

        [Test]
        public void Checker_ReportsMissingIdsAndRepeatedKeys()
        {
            var root = new GameObject("root").AddComponent<PersistentId>();
            foreach (var name in new[] { "one", "two" })
            {
                var child = new GameObject(name).AddComponent<PersistentId>();
                child.transform.SetParent(root.transform);
                child.localKey = "k1";
            }
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath); // checked before the generator fixes it

            Assert.That(PersistentIdChecker.Check(new string[0]).Select(p => p.message),
                Has.Some.Contains(PrefabPath).And.Some.Contains("'two' and 'one' have the same local key 'k1'"));
        }

        [Test]
        public void Problems_FailTheBuild()
        {
            Assert.DoesNotThrow(() => PersistentIdChecker.ThrowIfAny(new()));
            LogAssert.Expect(LogType.Error, new Regex("broken"));
            Assert.Throws<BuildFailedException>(() => PersistentIdChecker.ThrowIfAny(new() { ("broken", PrefabPath) }));
        }
    }
}
