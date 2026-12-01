using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class InputModeTests
{
    [Test]
    public void ToId_ConverteTodosOsModos()
    {
        Assert.That(InputModeInfo.ToId(InputMode.Camera), Is.EqualTo("camera"));
        Assert.That(InputModeInfo.ToId(InputMode.Keyboard), Is.EqualTo("keyboard"));
        Assert.That(InputModeInfo.ToId(InputMode.CameraKeyboard), Is.EqualTo("camera_keyboard"));
        Assert.That(InputModeInfo.ToId(InputMode.Network), Is.EqualTo("network"));
    }

    [Test]
    public void FromId_ConverteIdsConhecidos()
    {
        Assert.That(InputModeInfo.FromId("keyboard"), Is.EqualTo(InputMode.Keyboard));
        Assert.That(InputModeInfo.FromId("camera_keyboard"), Is.EqualTo(InputMode.CameraKeyboard));
        Assert.That(InputModeInfo.FromId("network"), Is.EqualTo(InputMode.Network));
        Assert.That(InputModeInfo.FromId("hybrid"), Is.EqualTo(InputMode.CameraKeyboard));
    }

    [Test]
    public void FromId_DesconhecidoOuNulo_CaiParaCamera()
    {
        Assert.That(InputModeInfo.FromId(null), Is.EqualTo(InputMode.Camera));
        Assert.That(InputModeInfo.FromId(""), Is.EqualTo(InputMode.Camera));
        Assert.That(InputModeInfo.FromId("coisa-nova"), Is.EqualTo(InputMode.Camera));
    }

    [Test]
    public void RoundTrip_PreservaOModo()
    {
        foreach (InputMode mode in System.Enum.GetValues<InputMode>())
        {
            string id = InputModeInfo.ToId(mode);
            Assert.That(InputModeInfo.FromId(id), Is.EqualTo(mode));
        }
    }

    [Test]
    public void Label_UsaTextosDaInterface()
    {
        Assert.That(InputModeInfo.Label(InputMode.Camera), Is.EqualTo("CÂMERA"));
        Assert.That(InputModeInfo.Label(InputMode.Keyboard), Is.EqualTo("TECLADO"));
        Assert.That(InputModeInfo.Label(InputMode.CameraKeyboard), Is.EqualTo("CÂMERA + TECLADO"));
        Assert.That(InputModeInfo.Label(InputMode.Network), Is.EqualTo("REDE LOCAL"));
    }
}
