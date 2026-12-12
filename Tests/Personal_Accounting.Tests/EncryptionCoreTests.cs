using System.Text;
using Personal_Accounting.Services;
using Xunit;

namespace Personal_Accounting.Tests;

public class EncryptionCoreTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1024)]
    [InlineData(65536)]
    public void Encrypt_Then_Decrypt_Restores_Plaintext(int size)
    {
        var plain = new byte[size];
        for (var i = 0; i < size; i++) plain[i] = (byte)(i * 31 % 251);

        var encrypted = EncryptionCore.Encrypt(plain, "sherry-123456");
        Assert.True(EncryptionCore.IsEncrypted(encrypted));

        var decrypted = EncryptionCore.TryDecrypt(encrypted, "sherry-123456");
        Assert.NotNull(decrypted);
        Assert.Equal(plain, decrypted!);
    }

    [Fact]
    public void Decrypt_With_Wrong_Password_Returns_Null()
    {
        var encrypted = EncryptionCore.Encrypt(Encoding.UTF8.GetBytes("家庭记账"), "right-password");
        Assert.Null(EncryptionCore.TryDecrypt(encrypted, "wrong-password"));
    }

    [Fact]
    public void Plain_Text_Is_Not_Recognized_As_Encrypted()
    {
        var bytes = Encoding.UTF8.GetBytes("日期,金额\n2026-12-12,10.00");
        Assert.False(EncryptionCore.IsEncrypted(bytes));
        Assert.Null(EncryptionCore.TryDecrypt(bytes, "any-password"));
    }

    [Fact]
    public void Tampered_Container_Returns_Null()
    {
        var encrypted = EncryptionCore.Encrypt(Encoding.UTF8.GetBytes("账单数据"), "sherry-123456");
        encrypted[^1] ^= 0xFF;

        Assert.Null(EncryptionCore.TryDecrypt(encrypted, "sherry-123456"));
    }

    [Fact]
    public void Same_Plaintext_Produces_Different_Ciphertext()
    {
        var plain = Encoding.UTF8.GetBytes("same content");
        var first = EncryptionCore.Encrypt(plain, "sherry-123456");
        var second = EncryptionCore.Encrypt(plain, "sherry-123456");

        Assert.NotEqual(first, second);
    }
}
