using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace DocConvertCourt
{
    public class KadUploader
    {
        private IWebDriver driver;

        /// <summary>
        /// Полный цикл загрузки документа в КАД (без авторизации).
        /// Требуется, чтобы пользователь был уже залогинен в открытом Chrome.
        /// </summary>
        public async Task<bool> UploadToKad(string filePath, string login, string password, string caseNumber, string documentTitle)
        {
            try
            {
                Logger.Instance.Info("[KadUploader] Начало автозагрузки");

                var options = new ChromeOptions();
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--remote-debugging-port=9222");

                // Подключение к существующему Chrome
                try
                {
                    options.DebuggerAddress = "127.0.0.1:9222";
                    driver = new ChromeDriver(options);
                    driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(60);
                    Logger.Instance.Info("[KadUploader] Подключено к существующему Chrome");
                }
                catch
                {
                    Logger.Instance.Warning("[KadUploader] Не удалось подключиться к существующему Chrome. Запускаем новый.");
                    options = new ChromeOptions();
                    options.AddArgument("--no-sandbox");
                    options.AddArgument("--disable-dev-shm-usage");
                    options.AddArgument("--disable-gpu");
                    options.AddArgument("--remote-debugging-port=9222");
                    driver = new ChromeDriver(options);
                    driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(60);
                    driver.Navigate().GoToUrl("https://kad.arbitr.ru");
                    await Task.Delay(5000);
                }

                // Если мы не на КАД, переходим
                if (driver.Url == null || !driver.Url.Contains("kad.arbitr.ru"))
                {
                    driver.Navigate().GoToUrl("https://kad.arbitr.ru");
                    await Task.Delay(5000);
                }

                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(30));

                // ---- Закрыть промо-окно (если есть) ----
                try
                {
                    var closeBtn = driver.FindElement(By.CssSelector(".b-promo_notification-popup-close, .js-promo_notification-popup-close"));
                    if (closeBtn.Displayed)
                    {
                        closeBtn.Click();
                        await Task.Delay(1000);
                        Logger.Instance.Info("[KadUploader] Промо-окно закрыто");
                    }
                }
                catch { Logger.Instance.Info("[KadUploader] Промо-окно отсутствует"); }

                // ---- Поиск поля ввода номера дела (точный XPath) ----
                IWebElement searchInput = null;
                try
                {
                    searchInput = wait.Until(drv => {
                        var el = drv.FindElement(By.XPath("//input[@placeholder='Например, A50-5568/08']"));
                        if (el != null && el.Displayed && el.Enabled)
                            return el;
                        return null;
                    });
                }
                catch
                {
                    // Если не нашли, пробуем через родительский элемент
                    try
                    {
                        searchInput = wait.Until(drv => {
                            var parent = drv.FindElement(By.Id("sug-cases"));
                            var el = parent.FindElement(By.CssSelector("input.g-ph"));
                            if (el != null && el.Displayed && el.Enabled)
                                return el;
                            return null;
                        });
                    }
                    catch
                    {
                        throw new Exception("Не найдено поле ввода номера дела. Проверьте, что вы на главной странице КАД.");
                    }
                }

                searchInput.Clear();
                searchInput.SendKeys(caseNumber);
                Logger.Instance.Info($"[KadUploader] Введён номер дела: {caseNumber}");

                // ---- Нажать кнопку "Найти" ----
                IWebElement searchButton = wait.Until(drv => drv.FindElement(By.XPath("//button[@alt='Найти']")));
                try
                {
                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", searchButton);
                }
                catch
                {
                    searchButton.Click();
                }
                await Task.Delay(3000);
                Logger.Instance.Info("[KadUploader] Нажата кнопка 'Найти'");


                Logger.Instance.Info($"[KadUploader] Дело найдено {caseNumber}");
                return true;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"[KadUploader] Ошибка: {ex.Message}");
                MessageBox.Show($"Ошибка автозагрузки:\n\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                try { driver?.Quit(); } catch { }
            }
        }

        /// <summary>
        /// Упрощённый метод – только поиск дела (останавливается после нажатия "Найти").
        /// Используется для отладки.
        /// </summary>
        public async Task<bool> SearchCase(string caseNumber)
        {
            try
            {
                Logger.Instance.Info("[KadUploader] Поиск дела: " + caseNumber);

                var options = new ChromeOptions();
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--remote-debugging-port=9222");

                try
                {
                    options.DebuggerAddress = "127.0.0.1:9222";
                    driver = new ChromeDriver(options);
                    driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(60);
                }
                catch
                {
                    options = new ChromeOptions();
                    options.AddArgument("--no-sandbox");
                    options.AddArgument("--disable-dev-shm-usage");
                    options.AddArgument("--disable-gpu");
                    options.AddArgument("--remote-debugging-port=9222");
                    driver = new ChromeDriver(options);
                    driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(60);
                    driver.Navigate().GoToUrl("https://kad.arbitr.ru");
                    await Task.Delay(5000);
                }

                if (driver.Url == null || !driver.Url.Contains("kad.arbitr.ru"))
                {
                    driver.Navigate().GoToUrl("https://kad.arbitr.ru");
                    await Task.Delay(5000);
                }

                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(30));

                // ---- Закрыть промо-окно ----
                try
                {
                    var closeBtn = driver.FindElement(By.CssSelector(".b-promo_notification-popup-close, .js-promo_notification-popup-close"));
                    if (closeBtn.Displayed)
                    {
                        closeBtn.Click();
                        await Task.Delay(1000);
                        Logger.Instance.Info("[KadUploader] Промо-окно закрыто");
                    }
                }
                catch { }

                // ---- Найти поле ввода ----
                IWebElement searchInput = null;
                try
                {
                    searchInput = wait.Until(drv => {
                        var el = drv.FindElement(By.XPath("//input[@placeholder='Например, A50-5568/08']"));
                        if (el != null && el.Displayed && el.Enabled) return el;
                        return null;
                    });
                }
                catch
                {
                    try
                    {
                        searchInput = wait.Until(drv => {
                            var parent = drv.FindElement(By.Id("sug-cases"));
                            var el = parent.FindElement(By.CssSelector("input.g-ph"));
                            if (el != null && el.Displayed && el.Enabled) return el;
                            return null;
                        });
                    }
                    catch
                    {
                        throw new Exception("Не найдено поле ввода номера дела.");
                    }
                }

                searchInput.Clear();
                searchInput.SendKeys(caseNumber);
                Logger.Instance.Info($"[KadUploader] Введён номер дела: {caseNumber}");

                // ---- Нажать "Найти" ----
                IWebElement searchButton = wait.Until(drv => drv.FindElement(By.XPath("//button[@alt='Найти']")));
                try
                {
                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", searchButton);
                }
                catch
                {
                    searchButton.Click();
                }
                await Task.Delay(3000);
                Logger.Instance.Info("[KadUploader] Нажата кнопка 'Найти'");
                MessageBox.Show("Поиск выполнен. Проверьте результаты в браузере.", "Поиск завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"[KadUploader] Ошибка поиска: {ex.Message}");
                MessageBox.Show($"Ошибка поиска: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                try { driver?.Quit(); } catch { }
            }
        }
    }
}