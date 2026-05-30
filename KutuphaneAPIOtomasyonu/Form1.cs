using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace KutuphaneAPIOtomasyonu
{
    public partial class Form1 : Form
    {
        private static readonly HttpClient client = new HttpClient();
        private readonly string baseUrl = "http://localhost/kutuphane-api/api/";

        private int seciliKitapId = 0;
        private List<Kitap> tumKitaplar = new List<Kitap>();

        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            VerileriGetir();
        }

        
        //kitapları çekme
        private async void VerileriGetir()
        {
            try
            {
                HttpResponseMessage response = await client.GetAsync(baseUrl + "oku.php");
                if (response.IsSuccessStatusCode)
                {
                    string jsonVeri = await response.Content.ReadAsStringAsync();
                    APIYanit sonuc = JsonSerializer.Deserialize<APIYanit>(jsonVeri);

                    tumKitaplar = sonuc.kayitlar; // Tüm listeyi hafızaya al
                    dgvKitaplar.DataSource = tumKitaplar; // Ekrana yansıt
                    Temizle();
                }
                else
                {
                    // Veritabanı boşsa (404 dönerse) tabloyu temizle
                    dgvKitaplar.DataSource = null;
                    tumKitaplar.Clear();
                }
            }
            catch (Exception ex) { MessageBox.Show("Bağlantı Hatası: " + ex.Message); }
        }

        // --- ARAMA KUTUSUNA YAZILDIKÇA ÇALIŞACAK KOD (Canlı Filtreleme) ---
        private void txtArama_TextChanged(object sender, EventArgs e)
        {
            string aranan = txtArama.Text.ToLower();

            // LINQ ile Kitap Adı veya ISBN içinde arama yapıyoruz
            var filtrelenmisListe = tumKitaplar.Where(k =>
                k.kitap_adi.ToLower().Contains(aranan) ||
                k.isbn.ToLower().Contains(aranan)
            ).ToList();

            dgvKitaplar.DataSource = filtrelenmisListe;
        }

        // --- TABLODAN SEÇİM YAPMA ---
        private void dgvKitaplar_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                DataGridViewRow satir = dgvKitaplar.Rows[e.RowIndex];
                seciliKitapId = Convert.ToInt32(satir.Cells["id"].Value);
                txtIsbn.Text = satir.Cells["isbn"].Value?.ToString();
                txtKitapAdi.Text = satir.Cells["kitap_adi"].Value?.ToString();
                txtYayinYili.Text = satir.Cells["yayin_yili"].Value?.ToString();
                txtYayineviId.Text = satir.Cells["yayinevi_id"].Value?.ToString();
            }
        }

        // --- EKLEME İŞLEMİ (POST) ---
        private async void btnEkle_Click(object sender, EventArgs e)
        {
            try
            {
                Kitap yeniKitap = KutulardanKitapOlustur();
                StringContent icerik = JsonIcerikHazirla(yeniKitap);

                HttpResponseMessage response = await client.PostAsync(baseUrl + "ekle.php", icerik);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Kitap başarıyla eklendi!", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    VerileriGetir(); // Tabloyu yenile
                }
                else MessageBox.Show("Eklenemedi! Lütfen alanları kontrol edin.");
            }
            catch (Exception ex) { MessageBox.Show("Hata: " + ex.Message); }
        }

        // --- GÜNCELLEME İŞLEMİ (PUT) ---
        private async void btnGuncelle_Click(object sender, EventArgs e)
        {
            if (seciliKitapId == 0)
            {
                MessageBox.Show("Lütfen tablodan güncellenecek kitabı seçin!", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Kitap guncelKitap = KutulardanKitapOlustur();
                guncelKitap.id = seciliKitapId;
                StringContent icerik = JsonIcerikHazirla(guncelKitap);

                HttpResponseMessage response = await client.PutAsync(baseUrl + "guncelle.php", icerik);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Kitap başarıyla güncellendi!", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    VerileriGetir();
                }
                else MessageBox.Show("Güncellenemedi!");
            }
            catch (Exception ex) { MessageBox.Show("Hata: " + ex.Message); }
        }

        // --- SİLME İŞLEMİ (DELETE) ---
        private async void btnSil_Click(object sender, EventArgs e)
        {
            if (seciliKitapId == 0)
            {
                MessageBox.Show("Lütfen tablodan silinecek kitabı seçin!", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult eminMisiniz = MessageBox.Show("Bu kitabı silmek istediğinize emin misiniz?", "Silme Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (eminMisiniz == DialogResult.No) return;

            try
            {
                string jsonVeri = $"{{\"id\": {seciliKitapId} }}";
                HttpRequestMessage request = new HttpRequestMessage
                {
                    Method = HttpMethod.Delete,
                    RequestUri = new Uri(baseUrl + "sil.php"),
                    Content = new StringContent(jsonVeri, Encoding.UTF8, "application/json")
                };

                HttpResponseMessage response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show("Kitap silindi!", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    VerileriGetir();
                }
                else MessageBox.Show("Silinemedi!");
            }
            catch (Exception ex) { MessageBox.Show("Hata: " + ex.Message); }
        }

        private Kitap KutulardanKitapOlustur()
        {
            return new Kitap
            {
                isbn = txtIsbn.Text,
                kitap_adi = txtKitapAdi.Text,
                yayin_yili = string.IsNullOrWhiteSpace(txtYayinYili.Text) ? 0 : int.Parse(txtYayinYili.Text),
                yayinevi_id = string.IsNullOrWhiteSpace(txtYayineviId.Text) ? 0 : int.Parse(txtYayineviId.Text),
                stok = 1,
                durum = 1
            };
        }

        private StringContent JsonIcerikHazirla(object veri)
        {
            string jsonVeri = JsonSerializer.Serialize(veri);
            return new StringContent(jsonVeri, Encoding.UTF8, "application/json");
        }

        private void Temizle()
        {
            seciliKitapId = 0;
            txtIsbn.Clear();
            txtKitapAdi.Clear();
            txtYayinYili.Clear();
            txtYayineviId.Clear();
            txtArama.Clear();
        }

        private void btnYenile_Click(object sender, EventArgs e)
        {
            VerileriGetir();
        }
    }

    public class Kitap
    {
        public int id { get; set; }
        public string isbn { get; set; }
        public string kitap_adi { get; set; }
        public int yayin_yili { get; set; }
        public int yayinevi_id { get; set; }
        public int stok { get; set; }
        public int durum { get; set; }
    }

    public class APIYanit
    {
        public List<Kitap> kayitlar { get; set; }
    }
}