using System.Collections;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>
    /// T-89 (CI): the first-person player walks, collides with a wall (reporting <c>Bumped</c>), stays inside the area
    /// limit and looks with a clamped pitch; the eye sits at eye height. Steps are driven directly, no devices.
    /// </summary>
    public class FirstPersonPlayerTests
    {
        private FirstPersonPlayer _player;
        private GameObject _wall;

        [TearDown]
        public void Clean()
        {
            if (_player != null)
            {
                Object.Destroy(_player.gameObject);
            }
            if (_wall != null)
            {
                Object.Destroy(_wall);
            }
        }

        [UnityTest]
        public IEnumerator WalksForwardAtEyeHeight()
        {
            _player = FirstPersonPlayer.Create(0, 0, 0, 20);
            yield return null;
            Assert.AreEqual(PlayerMotion.EyeHeight, _player.Eye.transform.position.y, 1e-3);
            for (var i = 0; i < 10; i++)
            {
                _player.Step(Vector2.up, false, 0.1f);
            }
            Assert.AreEqual(PlayerMotion.WalkSpeed, _player.FeetZ, 0.02);
            Assert.AreEqual(0, _player.FeetX, 0.02);
            Assert.IsFalse(_player.Bumped);
            Assert.AreEqual(0f, _player.Elevation);
        }

        [UnityTest]
        public IEnumerator AWallStopsTheBodyAndReportsBumped()
        {
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.transform.position = new Vector3(0, 1, 2);
            _wall.transform.localScale = new Vector3(4, 2, 0.2f);
            Physics.SyncTransforms();
            _player = FirstPersonPlayer.Create(0, 0, 0, 20);
            yield return null;
            var bumped = false;
            for (var i = 0; i < 30; i++)
            {
                _player.Step(Vector2.up, false, 0.1f);
                bumped |= _player.Bumped;
            }
            Assert.IsTrue(bumped, "touching the wall is a bump");
            Assert.Less(_player.FeetZ, 1.9f - FirstPersonPlayer.BodyRadius + 0.05f, "the body stays in front of the wall");
        }

        [UnityTest]
        public IEnumerator TheAreaLimitHoldsWithoutABump()
        {
            _player = FirstPersonPlayer.Create(9, -9, Mathf.PI / 4 * 3, 20);
            yield return null;
            for (var i = 0; i < 100; i++)
            {
                _player.Step(Vector2.up, true, 0.1f);
                Assert.IsFalse(_player.Bumped, "the limit is not an obstacle");
            }
            Assert.AreEqual(9.7f, _player.FeetX, 1e-3);
            Assert.AreEqual(-9.7f, _player.FeetZ, 1e-3);
            _player.Teleport(50, 50, 0);
            Assert.AreEqual(9.7f, _player.FeetX, 1e-3);
            Assert.AreEqual(9.7f, _player.FeetZ, 1e-3);
        }

        [UnityTest]
        public IEnumerator FrozenInputNeitherMovesNorTurns()
        {
            _player = FirstPersonPlayer.Create(0, 0, 0, 20);
            yield return null;
            _player.InputEnabled = false;
            _player.Step(Vector2.up, false, 1f);
            _player.Turn(new Vector2(100, 0), true, 1f);
            Assert.AreEqual(0, _player.FeetZ, 1e-4);
            Assert.AreEqual(0, _player.Yaw, 1e-4);
        }

        [UnityTest]
        public IEnumerator TheLockClickLogsNothing()
        {
            _player = FirstPersonPlayer.Create(0, 0, 0, 20);
            yield return null;
            _player.RequestCursorLock(); // batchmode refuses like a browser without a gesture: no error either way
            _player.RequestCursorLock();
            FirstPersonPlayer.ReleaseCursor();
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
