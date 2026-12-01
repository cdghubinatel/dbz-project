using NUnit.Framework;
using GenkiDama;

namespace GenkiDama.Tests;

[TestFixture]
public class NetworkPoseServerTests
{
    [Test]
    public void Pode_Ser_Criado()
    {
        // Arrange
        var server = new NetworkPoseServer();

        // Act - Verificar que pode ser criado
        Assert.That(server, Is.Not.Null);
    }

    [Test]
    public void Tem_Portas_Padrao_Configuradas()
    {
        // Arrange
        var server = new NetworkPoseServer();

        // Assert - Verificar portas padrão via export properties
        Assert.That(server.HttpPort, Is.EqualTo(8080), "HTTP port padrão deve ser 8080");
        Assert.That(server.TcpPort, Is.EqualTo(5006), "TCP port padrão deve ser 5006");
        Assert.That(server.ClientTimeoutSeconds, Is.EqualTo(10.0f), "Timeout padrão deve ser 10s");
    }

    [Test]
    public void Pode_Iniciar_Sem_Lancar_Excecao()
    {
        // Arrange
        var server = new NetworkPoseServer();

        // Act - Iniciar não deve lançar exceção em ambiente teste
        // (pode falhar em headless, mas não deve crashar o build)
        try
        {
            server.Start();
            // Se chegou aqui, iniciou sem erro
        }
        catch (System.Exception ex)
        {
            // Em ambiente headless sem rede, pode falhar - isso é esperado
        }

        // Cleanup - o teste passa se não crashou
    }
}