using NUnit.Framework;
using UnityEngine;

namespace Doom.Map.Tests
{
    /// The 3D models take the EnhancedLightSystem lamps and flashes as an
    /// addition over their unlit albedo. 0.5 shipped first and was barely
    /// visible in game (2026-12-27), hence 1.5. The models build their materials
    /// from the shader's defaults, so the default IS the shipped strength.
    public class ModelLightShaderTests
    {
        const string ShaderPath = "ExperimentalPickups/DoomExperimentalPickupUnlit";

        [Test]
        public void Model_shader_ships_the_chosen_light_strength()
        {
            var shader = Resources.Load<Shader>(ShaderPath);
            Assert.That(shader, Is.Not.Null);
            var material = new Material(shader);
            try
            {
                Assert.That(material.GetFloat("_DynamicLight"),
                    Is.EqualTo(1.5f).Within(1e-4f));
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void Model_shader_declares_the_additional_lights_variant()
        {
            var shader = Resources.Load<Shader>(ShaderPath);
            Assert.That(
                shader.keywordSpace.FindKeyword("_ADDITIONAL_LIGHTS").isValid,
                Is.True, "without the variant the light loop compiles out silently");
        }
    }
}
