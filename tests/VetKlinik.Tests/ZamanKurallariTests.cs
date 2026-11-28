using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// T1 - T11: veritabanı gerekmeyen saf zaman kuralları.
public class ZamanKurallariTests
{
    private static DateTime Saat(int saat, int dakika) => new(2030, 1, 7, saat, dakika, 0);

    [Fact]
    public void KismiCakisma_Sol_Cakisir() =>
        Assert.True(ZamanKurallari.Cakisiyor(Saat(10, 0), Saat(10, 45), Saat(10, 30), Saat(11, 0)));

    [Fact]
    public void KismiCakisma_Sag_Cakisir() =>
        Assert.True(ZamanKurallari.Cakisiyor(Saat(10, 30), Saat(11, 0), Saat(10, 0), Saat(10, 45)));

    [Fact]
    public void Icinde_Cakisir() =>
        Assert.True(ZamanKurallari.Cakisiyor(Saat(10, 0), Saat(11, 0), Saat(10, 15), Saat(10, 30)));

    [Fact]
    public void Kapsayan_Cakisir() =>
        Assert.True(ZamanKurallari.Cakisiyor(Saat(10, 15), Saat(10, 30), Saat(10, 0), Saat(11, 0)));

    [Fact]
    public void AyniAralik_Cakisir() =>
        Assert.True(ZamanKurallari.Cakisiyor(Saat(10, 0), Saat(10, 30), Saat(10, 0), Saat(10, 30)));

    [Fact]
    public void Bitisik_Cakismaz() =>
        Assert.False(ZamanKurallari.Cakisiyor(Saat(10, 0), Saat(10, 30), Saat(10, 30), Saat(11, 0)));

    [Fact]
    public void Ayri_Cakismaz() =>
        Assert.False(ZamanKurallari.Cakisiyor(Saat(9, 0), Saat(9, 30), Saat(14, 0), Saat(14, 30)));

    [Fact]
    public void BitisBloguAsiyor_AraliktaDegil() =>
        Assert.False(ZamanKurallari.AraliktaMi(
            new TimeOnly(16, 30), new TimeOnly(17, 30), new TimeOnly(9, 0), new TimeOnly(17, 0)));

    [Fact]
    public void TamSigiyor_Araliktadir() =>
        Assert.True(ZamanKurallari.AraliktaMi(
            new TimeOnly(16, 0), new TimeOnly(17, 0), new TimeOnly(9, 0), new TimeOnly(17, 0)));

    [Fact]
    public void BlokOncesiBaslangic_AraliktaDegil() =>
        Assert.False(ZamanKurallari.AraliktaMi(
            new TimeOnly(8, 45), new TimeOnly(9, 15), new TimeOnly(9, 0), new TimeOnly(17, 0)));

    [Fact]
    public void SlotlariUret_30DakikaIcinUcSlot()
    {
        var slotlar = ZamanKurallari.SlotlariUret(new TimeOnly(9, 0), new TimeOnly(10, 0), 30, 15);

        Assert.Equal([new TimeOnly(9, 0), new TimeOnly(9, 15), new TimeOnly(9, 30)], slotlar);
    }
}
