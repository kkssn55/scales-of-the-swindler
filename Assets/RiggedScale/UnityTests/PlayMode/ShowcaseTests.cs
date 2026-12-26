using NUnit.Framework;
using UnityEngine;

namespace RiggedScale.Tests
{
    public class ShowcaseTests
    {
        [Test]
        public void SixDecorationsLoadWithTheirMapsAndStayWithinBudget()
        {
            long triangles = 0;
            foreach (string name in new[] { "Keeper", "Shelf", "Pendant", "Walnut", "Street", "Ring" })
            {
                var mesh = Resources.Load<Mesh>("Showcase/" + name);
                var map = Resources.Load<Texture2D>("Showcase/" + name + "Map");
                Assert.IsNotNull(mesh, name);
                Assert.IsNotNull(map, name);
                Assert.That(map.width, Is.InRange(256, 512), name);
                Assert.AreEqual(mesh.vertexCount, mesh.uv.Length, name);
                Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, name);
                Assert.That(mesh.bounds.size.y, Is.InRange(0.95f, 1.05f), name);
                triangles += mesh.GetIndexCount(0) / 3;
            }
            Assert.That(triangles, Is.InRange(20000L, 27000L));
        }
    }
}
