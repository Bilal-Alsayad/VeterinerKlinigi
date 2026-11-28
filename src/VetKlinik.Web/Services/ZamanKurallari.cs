namespace VetKlinik.Web.Services;

// Veritabanına dokunmayan saf zaman kuralları. M3'te birim testleri yazılacak.
public static class ZamanKurallari
{
    // İki aralık çakışıyor mu? Bitiş saati dahil değildir: 10:00-10:30 ile 10:30-11:00 çakışmaz.
    public static bool Cakisiyor(DateTime aBas, DateTime aBit, DateTime bBas, DateTime bBit) =>
        aBas < bBit && bBas < aBit;

    // Randevu aralığı müsaitlik bloğunun içine tamamen sığıyor mu? Bitiş saati de sığmalı.
    public static bool AraliktaMi(TimeOnly bas, TimeOnly bit, TimeOnly blokBas, TimeOnly blokBit) =>
        bas >= blokBas && bit <= blokBit;

    // Bloğun içinde, hizmet süresi sığan başlangıç saatlerini adimDakika aralıkla üretir.
    public static List<TimeOnly> SlotlariUret(TimeOnly blokBas, TimeOnly blokBit, int sureDakika, int adimDakika = 15)
    {
        var slotlar = new List<TimeOnly>();
        if (sureDakika <= 0 || adimDakika <= 0)
        {
            return slotlar;
        }

        // TimeOnly gece yarısında başa sardığı için dakika cinsinden hesaplanır.
        var bitisDakika = blokBit.Hour * 60 + blokBit.Minute;
        for (var dakika = blokBas.Hour * 60 + blokBas.Minute; dakika + sureDakika <= bitisDakika; dakika += adimDakika)
        {
            slotlar.Add(new TimeOnly(dakika / 60, dakika % 60));
        }

        return slotlar;
    }
}
