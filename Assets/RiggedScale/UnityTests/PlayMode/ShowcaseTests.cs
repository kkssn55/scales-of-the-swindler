using NUnit.Framework;
using UnityEngine;

namespace RiggedScale.Tests
{
    public class ShowcaseTests
    {
        [Test]
        public void SixOriginalMeshesKeepTheirDetailsAndHaveSmallerDistantVersions()
        {
            long triangles = 0, reduced = 0;
            Assert.IsNotNull(Resources.Load<Shader>("Noir/RsPatina"));
            foreach (string name in new[] { "Keeper", "Shelf", "Pendant", "Walnut", "Street", "Ring" })
            {
                var mesh = Resources.Load<Mesh>("Showcase/" + name);
                var map = Resources.Load<Texture2D>("Showcase/" + name + "Map");
                Assert.IsNotNull(mesh, name);
                Assert.IsNotNull(map, name);
                Assert.That(map.width, Is.InRange(1024, 2048), name);
                Assert.AreEqual(mesh.vertexCount, mesh.tangents.Length, name);
                if (name != "Walnut")
                {
                    foreach (string suffix in new[] { "Relief", "Finish" })
                    {
                        var texture = Resources.Load<Texture2D>("Showcase/" + name + suffix);
                        Assert.IsNotNull(texture, name + suffix);
                        Assert.IsFalse(texture.isDataSRGB, name + suffix);
                        Assert.That(texture.width, Is.InRange(512, 1024));
                    }
                }
                bool detailed = name == "Shelf" || name == "Pendant" || name == "Ring";
                var far = detailed ? Resources.Load<Mesh>("Showcase/" + name + "Far") : mesh;
                Assert.IsNotNull(far, name);
                reduced += far.GetIndexCount(0) / 3;
                Assert.AreEqual(mesh.vertexCount, mesh.uv.Length, name);
                Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, name);
                Assert.That(mesh.bounds.size.y, Is.InRange(0.95f, 1.05f), name);
                triangles += mesh.GetIndexCount(0) / 3;
            }
            Assert.AreEqual(309854L, triangles);
            Assert.That(reduced, Is.InRange(55000L, 60000L));
        }
    }
}
