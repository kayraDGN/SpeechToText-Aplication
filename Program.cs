using System;
using System.Linq;
using NAudio.Wave;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.SpeechRecognition;

namespace SpeechToText
{
    class Program
    {
        static SpeechRecognizer? speechRecognizer;
        static WaveInEvent? waveIn;
        static bool isListening = false;

        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Speech To Text Uygulaması ===");
            Console.WriteLine("NAudio ve Windows.Media.SpeechRecognition kullanılıyor");
            Console.WriteLine();

            // Mikrofon cihazlarını listele
            Console.WriteLine("Mevcut mikrofon cihazları:");
            for (int i = 0; i < WaveIn.DeviceCount; i++)
            {
                var deviceInfo = WaveIn.GetCapabilities(i);
                Console.WriteLine($"  [{i}] {deviceInfo.ProductName}");
            }
            Console.WriteLine();

            try
            {
                await InitializeSpeechRecognition();
                
                Console.WriteLine("Komutlar:");
                Console.WriteLine("  'başla' veya 'start' - Dinlemeyi başlat");
                Console.WriteLine("  'dur' veya 'stop' - Dinlemeyi durdur");
                Console.WriteLine("  'çık' veya 'quit' - Uygulamadan çık");
                Console.WriteLine();

                string? command;
                do
                {
                    Console.Write("Komut girin: ");
                    command = Console.ReadLine()?.ToLower();

                    if (command == "başla" || command == "start")
                    {
                        await StartListening();
                    }
                    else if (command == "dur" || command == "stop")
                    {
                        await StopListening();
                    }
                    else if (command != "çık" && command != "quit")
                    {
                        Console.WriteLine("Geçersiz komut! Lütfen 'başla', 'dur' veya 'çık' yazın.");
                    }
                } while (command != "çık" && command != "quit");

                await StopListening();
                await Cleanup();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Hata: {ex.Message}");
                Console.WriteLine($"Detay: {ex.StackTrace}");
            }
        }

        static async Task InitializeSpeechRecognition()
        {
            try
            {
                // Önce sistemin desteklediği dilleri kontrol et
                var availableLanguages = Windows.Media.SpeechRecognition.SpeechRecognizer.SupportedGrammarLanguages;
                Console.WriteLine($"Desteklenen diller ({availableLanguages.Count}):");
                foreach (var lang in availableLanguages)
                {
                    Console.WriteLine($"  - {lang.DisplayName} ({lang.LanguageTag})");
                }
                Console.WriteLine();

                // Türkçe'yi dene, yoksa desteklenen dillerden birini kullan
                Windows.Globalization.Language selectedLanguage;
                
                // Önce Türkçe destekleniyor mu kontrol et
                var turkishLang = availableLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("tr"));
                
                if (turkishLang != null)
                {
                    selectedLanguage = turkishLang;
                    Console.WriteLine($"Türkçe bulundu ve kullanılıyor: {selectedLanguage.DisplayName}");
                }
                else
                {
                    // Türkçe yoksa desteklenen dillerden ilkini kullan
                    if (availableLanguages.Count > 0)
                    {
                        selectedLanguage = availableLanguages[0];
                        Console.WriteLine($"Türkçe desteklenmiyor, {selectedLanguage.DisplayName} kullanılıyor.");
                    }
                    else
                    {
                        throw new Exception("Hiçbir dil paketi yüklü değil!");
                    }
                }

                // Windows Speech Recognizer oluştur
                speechRecognizer = new SpeechRecognizer(selectedLanguage);
                
                // Dictation topic ile gramer ekle (serbest konuşma)
                var dictationGrammar = new SpeechRecognitionTopicConstraint(SpeechRecognitionScenario.Dictation, "dictation");
                speechRecognizer.UIOptions.AudiblePrompt = "Konuşun...";
                speechRecognizer.UIOptions.ExampleText = "Merhaba, bu bir test mesajıdır.";

                // Constraint'i ekle
                speechRecognizer.Constraints.Add(dictationGrammar);

                // Olay işleyicileri
                speechRecognizer.ContinuousRecognitionSession.ResultGenerated += OnSpeechRecognized;
                speechRecognizer.ContinuousRecognitionSession.Completed += OnRecognitionCompleted;

                await speechRecognizer.CompileConstraintsAsync();

                Console.WriteLine($"Konuşma tanıma motoru hazır ({selectedLanguage.DisplayName})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Konuşma tanıma başlatılamadı: {ex.Message}");
                Console.WriteLine("Not: Windows konuşma tanıma servislerinin aktif olması gerekiyor.");
                Console.WriteLine("Not: Türkçe dil paketi yüklemek için Windows Ayarlar > Zaman ve Dil > Dil bölümünden Türkçe konuşma paketini yükleyin.");
                throw;
            }
        }

        static async Task StartListening()
        {
            if (isListening)
            {
                Console.WriteLine("Zaten dinleniyor...");
                return;
            }

            try
            {
                // Windows Speech Recognition kendi mikrofon erişimini yönetiyor
                // NAudio ile çakışmayı önlemek için sadece gösterim amaçlı kullanıyoruz
                Console.WriteLine("\n[Başlatılıyor] Konuşma tanıma başlatılıyor...");
                
                // Windows Speech Recognition'i başlat
                if (speechRecognizer != null)
                {
                    Console.WriteLine("[Bilgi] Windows Speech Recognition başlatılıyor...");
                    await speechRecognizer.ContinuousRecognitionSession.StartAsync();
                    Console.WriteLine("[Bilgi] Windows Speech Recognition başlatıldı.");
                }
                else
                {
                    throw new Exception("Konuşma tanıma motoru hazır değil!");
                }

                // NAudio'yu sadece gösterim amaçlı başlat (gerçek işlem Windows Speech Recognition yapıyor)
                try
                {
                    waveIn = new WaveInEvent
                    {
                        DeviceNumber = 0,
                        WaveFormat = new WaveFormat(16000, 16, 1)
                    };
                    waveIn.DataAvailable += OnDataAvailable;
                    waveIn.StartRecording();
                    Console.WriteLine("[Bilgi] NAudio mikrofon erişimi aktif (gösterim amaçlı).");
                }
                catch (Exception audioEx)
                {
                    Console.WriteLine($"[Uyarı] NAudio başlatılamadı: {audioEx.Message}");
                    Console.WriteLine("[Bilgi] Windows Speech Recognition ile devam ediliyor...");
                }

                isListening = true;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\n✓ [BAŞLADI] Mikrofon dinleniyor... Konuşun!");
                Console.WriteLine("   (Tanınan metinler aşağıda görünecek)");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                // Hata olursa kaynakları hemen temizle
                try
                {
                    waveIn?.StopRecording();
                    waveIn?.Dispose();
                    waveIn = null;
                }
                catch { }
                
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n[Dinleme başlatılamadı] {ex.Message}");
                Console.ResetColor();
                
                // Konuşma gizlilik politikası hatası için özel mesaj
                if (ex.Message.Contains("privacy policy") || ex.Message.Contains("gizlilik"))
                {
                    Console.WriteLine("\n⚠️  Windows konuşma gizlilik ayarları etkinleştirilmemiş!");
                    Console.WriteLine("\nÇözüm:");
                    Console.WriteLine("1. Windows Ayarlar'ı açın (Win + I)");
                    Console.WriteLine("2. 'Gizlilik ve Güvenlik' > 'Konuşma' bölümüne gidin");
                    Console.WriteLine("3. 'Konuşma tanımayı etkinleştir' seçeneğini AÇIK yapın");
                    Console.WriteLine("4. Veya direkt şu ayarı açın:");
                    Console.WriteLine("   ms-settings:privacy-speech");
                    Console.WriteLine("\nWindows Ayarlar'ı şimdi açmak ister misiniz? (e/h): ");
                    
                    try
                    {
                        var response = Console.ReadLine()?.ToLower();
                        if (response == "e" || response == "evet" || response == "y" || response == "yes")
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = "ms-settings:privacy-speech",
                                UseShellExecute = true
                            });
                            Console.WriteLine("\nWindows Ayarlar açıldı. Lütfen konuşma tanımayı etkinleştirin.");
                        }
                    }
                    catch
                    {
                        Console.WriteLine("Ayarlar otomatik açılamadı. Manuel olarak açmanız gerekiyor.");
                    }
                    
                    Console.WriteLine("\nNot: Bu ayar etkinleştirildikten sonra uygulamayı yeniden başlatın.");
                }
            }
        }

        static async Task StopListening()
        {
            if (!isListening)
            {
                return;
            }

            try
            {
                // Önce Windows Speech Recognition'i durdur
                if (speechRecognizer != null)
                {
                    try
                    {
                        await speechRecognizer.ContinuousRecognitionSession.StopAsync();
                    }
                    catch { }
                    
                    // Ses girişi Windows tarafından yönetiliyor, ekstra temizlik gerekmez
                }

                // Sonra NAudio kaydını durdur
                if (waveIn != null)
                {
                    try
                    {
                        waveIn.DataAvailable -= OnDataAvailable; // Event handler'ı kaldır
                        waveIn.StopRecording();
                    }
                    catch { }
                    
                    try
                    {
                        waveIn.Dispose();
                    }
                    catch { }
                    
                    waveIn = null;
                }

                isListening = false;
                Console.WriteLine("\n[Durdu] Dinleme durduruldu ve tüm kaynaklar kapatıldı.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Dinleme durdurulurken hata: {ex.Message}");
                // Yine de kaynakları temizlemeye çalış
                try
                {
                    waveIn?.StopRecording();
                    waveIn?.Dispose();
                    waveIn = null;
                    isListening = false;
                }
                catch { }
            }
        }

        static void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            // NAudio ile gelen ses verisi burada işlenebilir
            // Windows Speech Recognition kendi ses girişini yönetiyor
            // Bu metod NAudio'nun çalıştığını doğrulamak için eklenmiştir
            // Gerçek konuşma tanıma Windows Speech Recognition tarafından yapılıyor
        }

        static void OnSpeechRecognized(SpeechContinuousRecognitionSession session, SpeechContinuousRecognitionResultGeneratedEventArgs args)
        {
            // Bu metod başka bir thread'den çağrılabilir, güvenli yazdırma yapalım
            try
            {
                if (args.Result.Status == SpeechRecognitionResultStatus.Success && !string.IsNullOrEmpty(args.Result.Text))
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\n✓ [TANINDI] {args.Result.Text}");
                    Console.ResetColor();
                    Console.WriteLine($"   Güven skoru: {args.Result.Confidence:P2}");
                    
                    // Ek bilgi
                    if (args.Result.Confidence < 0.5)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("   ⚠ Düşük güven skoru - ses netliğini kontrol edin");
                        Console.ResetColor();
                    }
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"\n✗ [REDDEDİLDİ] Konuşma tanınamadı");
                    if (args.Result.Status != SpeechRecognitionResultStatus.Success)
                    {
                        Console.WriteLine($"   Durum: {args.Result.Status}");
                    }
                    Console.ResetColor();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n[Event Handler Hatası] {ex.Message}");
            }
        }

        static void OnRecognitionCompleted(SpeechContinuousRecognitionSession session, SpeechContinuousRecognitionCompletedEventArgs args)
        {
            try
            {
                if (args.Status != SpeechRecognitionResultStatus.Success)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"\n⚠ [DURDU] Tanıma durdu");
                    Console.WriteLine($"   Durum: {args.Status}");
                    Console.ResetColor();
                    
                    // Hata durumunda detay
                    if (args.Status == SpeechRecognitionResultStatus.TopicLanguageNotSupported)
                    {
                        Console.WriteLine("   Dil paketi desteklenmiyor!");
                    }
                    else if (args.Status == SpeechRecognitionResultStatus.GrammarCompilationFailure)
                    {
                        Console.WriteLine("   Gramer derleme hatası!");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n[Completed Event Handler Hatası] {ex.Message}");
            }
        }

        static async Task Cleanup()
        {
            await StopListening();
            
            // Tüm kaynakları temizle
            try
            {
                speechRecognizer?.Dispose();
                speechRecognizer = null;
            }
            catch { }
            
            try
            {
                waveIn?.StopRecording();
                waveIn?.Dispose();
                waveIn = null;
            }
            catch { }
            
            Console.WriteLine("\nUygulama kapatılıyor... Tüm kaynaklar temizlendi.");
        }
    }
}

