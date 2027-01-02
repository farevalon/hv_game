#nullable enable

using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    /// <summary>When the headset's panels and the thermographic camera's picture are drawn (T-552).</summary>
    public class PictureTurnsTests
    {
        private readonly Random _random = new(552);

        private bool Now(double share) => _random.NextDouble() < share;

        [Test]
        public void ThePanelsAndTheCameraNeverShareAFrame()
        {
            var turns = new XrPictureTurns();
            var (panels, camera, sincePanels, sinceCamera, news, waited) = (0, 0, 0, 0, false, 0);
            for (var i = 0; i < 20000; i++)
            {
                news = Now(0.1);
                var held = i % 700 > 200;
                turns.Tick(news, i % 200 > 170, held, dialog: false);
                Assert.That(turns.Panels && turns.Camera, Is.False, $"frame {i}");
                Assert.That(held || !turns.Camera, Is.True, $"frame {i}: no camera in the hand");
                waited = turns.Panels ? 0 : waited > 0 || news ? waited + 1 : 0;
                Assert.That(waited, Is.LessThan(2), $"frame {i}: news waits at most one frame");
                (sincePanels, sinceCamera) = (turns.Panels ? 0 : sincePanels + 1, turns.Camera || !held ? 0 : sinceCamera + 1);
                Assert.That(sincePanels, Is.LessThanOrEqualTo(XrBoards.PlayFrames), $"frame {i}");
                Assert.That(sinceCamera, Is.LessThanOrEqualTo(XrBoards.PlayFrames), $"frame {i}");
                (panels, camera) = (panels + (turns.Panels ? 1 : 0), camera + (turns.Camera ? 1 : 0));
            }
            Assert.That(panels, Is.LessThan(12000));
            Assert.That(camera, Is.GreaterThan(3000));
        }

        [Test]
        public void WithoutNewsThePanelsAreDrawnRightAfterTheCamera()
        {
            var turns = new XrPictureTurns();
            var seen = new List<string>();
            for (var i = 0; i < 8; i++)
            {
                turns.Tick(false, false, camera: true, dialog: false);
                seen.Add(turns.Camera ? "camera" : turns.Panels ? "panels" : "-");
            }
            Assert.That(seen, Is.EqualTo(new[] { "-", "camera", "panels", "-", "-", "camera", "panels", "-" }));
            for (var i = 0; i < 8; i++)
            {
                turns.Tick(false, false, camera: true, dialog: true);
                Assert.That((turns.Panels, turns.Camera), Is.EqualTo((true, false)), "an open dialog follows the pointer in every frame");
            }
        }
    }
}
