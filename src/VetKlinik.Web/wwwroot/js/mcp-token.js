// Yeni oluşturulan MCP tokenini panoya kopyalar.
$(function () {
    $('#tokenKopyala').on('click', function () {
        var dugme = $(this);
        var alan = document.getElementById(dugme.data('hedef'));
        alan.select();

        var tamam = function () {
            dugme.find('span').text('Kopyalandı');
        };

        if (navigator.clipboard && window.isSecureContext) {
            navigator.clipboard.writeText(alan.value).then(tamam);
        } else {
            // http://localhost dışında clipboard API çalışmayabilir.
            document.execCommand('copy');
            tamam();
        }
    });
});
