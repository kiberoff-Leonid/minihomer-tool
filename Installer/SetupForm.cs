using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace MiniHomerSetup
{
    internal sealed class SetupForm : Form
    {
        private readonly TextBox _path;
        private readonly CheckBox _desktop;
        private readonly CheckBox _run;
        private readonly Label _status;
        private readonly Label _netStatus;
        private readonly Label _driverStatus;
        private readonly Button _btnNet;
        private readonly Button _btnDriver;
        private readonly Label _prereqHint;

        public SetupForm()
        {
            Text = "Установка miniHomer Tool 1.0.1";
            ClientSize = new Size(600, 540);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f);

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { /* ignore */ }

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 92,
                BackColor = Color.FromArgb(25, 118, 210)
            };

            header.Controls.Add(new Label
            {
                Text = "miniHomer Tool 1.0",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 18f),
                AutoSize = true,
                Left = 24,
                Top = 14
            });

            header.Controls.Add(new Label
            {
                Text = "Точки miniHomer на карте: чтение, правка, запись, GPX",
                ForeColor = Color.FromArgb(220, 235, 250),
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Left = 26,
                Top = 54
            });

            Controls.Add(header);

            Controls.Add(new Label
            {
                Text = "Папка установки:",
                AutoSize = true,
                Left = 24,
                Top = 106
            });

            _path = new TextBox
            {
                Text = InstallEngine.DefaultDirectory,
                Left = 24,
                Top = 128,
                Width = 440,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_path);

            var browse = new Button
            {
                Text = "Обзор…",
                Left = 474,
                Top = 126,
                Width = 100,
                Height = 27,
                FlatStyle = FlatStyle.System
            };
            browse.Click += (s, e) =>
            {
                using (var dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Куда установить miniHomer Tool";
                    dialog.SelectedPath = _path.Text;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        _path.Text = dialog.SelectedPath;
                }
            };
            Controls.Add(browse);

            _desktop = new CheckBox
            {
                Text = "Создать ярлык на рабочем столе",
                Left = 24,
                Top = 168,
                AutoSize = true,
                Checked = true
            };
            Controls.Add(_desktop);

            _run = new CheckBox
            {
                Text = "Запустить программу после установки",
                Left = 24,
                Top = 194,
                AutoSize = true,
                Checked = true
            };
            Controls.Add(_run);

            Controls.Add(new Label
            {
                Text = "Компоненты",
                Font = new Font("Segoe UI Semibold", 9.5f),
                AutoSize = true,
                Left = 24,
                Top = 232
            });

            Controls.Add(new Label
            {
                Text = ".NET Framework 4.8",
                AutoSize = true,
                Left = 24,
                Top = 262
            });

            _netStatus = new Label
            {
                AutoSize = true,
                Left = 170,
                Top = 262
            };
            Controls.Add(_netStatus);

            _btnNet = new Button
            {
                Text = "Установить .NET",
                Left = 440,
                Top = 257,
                Width = 134,
                Height = 28,
                FlatStyle = FlatStyle.System
            };
            _btnNet.Click += (s, e) => RunNet();
            Controls.Add(_btnNet);

            Controls.Add(new Label
            {
                Text = "Драйвер Prolific PL2303",
                AutoSize = true,
                Left = 24,
                Top = 298
            });

            _driverStatus = new Label
            {
                AutoSize = true,
                Left = 200,
                Top = 298
            };
            Controls.Add(_driverStatus);

            _btnDriver = new Button
            {
                Text = "Установить драйвер",
                Left = 420,
                Top = 293,
                Width = 154,
                Height = 28,
                FlatStyle = FlatStyle.System
            };
            _btnDriver.Click += (s, e) => RunDriver();
            Controls.Add(_btnDriver);

            _prereqHint = new Label
            {
                ForeColor = Color.FromArgb(150, 95, 0),
                Font = new Font("Segoe UI", 8.25f),
                Left = 24,
                Top = 330,
                Width = 550,
                Height = 34
            };
            Controls.Add(_prereqHint);

            Controls.Add(new Label
            {
                Text = "Установщик .NET и драйвер PL2303 лежат в папке Prereq рядом с этим файлом.\n" +
                       "Если .NET 4.8 ещё нет (старая Windows 10), запустите сначала Install.cmd.\n" +
                       "Программа не подписана, поэтому SmartScreen может спросить подтверждение.",
                ForeColor = Color.FromArgb(100, 100, 100),
                Font = new Font("Segoe UI", 8.25f),
                Left = 24,
                Top = 372,
                Width = 550,
                Height = 52
            });

            _status = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(25, 118, 210),
                Left = 24,
                Top = 434,
                Width = 330,
                Height = 20
            };
            Controls.Add(_status);

            var install = new Button
            {
                Text = "Установить",
                Left = 440,
                Top = 478,
                Width = 134,
                Height = 40,
                BackColor = Color.FromArgb(25, 118, 210),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            install.FlatAppearance.BorderSize = 0;
            install.Click += (s, e) => Install();
            Controls.Add(install);

            var cancel = new Button
            {
                Text = "Отмена",
                Left = 330,
                Top = 478,
                Width = 100,
                Height = 40,
                FlatStyle = FlatStyle.System
            };
            cancel.Click += (s, e) => Close();
            Controls.Add(cancel);

            AcceptButton = install;
            CancelButton = cancel;

            RefreshPrerequisites();
        }

        private void RefreshPrerequisites()
        {
            bool net = Prerequisites.Net48Installed;
            _netStatus.Text = net ? "установлен" : "не установлен";
            _netStatus.ForeColor = net ? Color.FromArgb(46, 125, 50) : Color.FromArgb(198, 40, 40);
            _btnNet.Text = net ? "Установлен" : "Установить .NET";
            _btnNet.Enabled = !net && !string.IsNullOrEmpty(Prerequisites.NetInstaller);

            bool driver = Prerequisites.ProlificDriverInstalled;
            _driverStatus.Text = driver ? "установлен" : "не обнаружен";
            _driverStatus.ForeColor = driver ? Color.FromArgb(46, 125, 50) : Color.FromArgb(150, 95, 0);
            _btnDriver.Enabled = !string.IsNullOrEmpty(Prerequisites.DriverInstaller);
            _btnDriver.Text = driver ? "Переустановить" : "Установить драйвер";

            if (string.IsNullOrEmpty(Prerequisites.NetInstaller) ||
                string.IsNullOrEmpty(Prerequisites.DriverInstaller))
            {
                _prereqHint.Text = "Не все файлы Prereq найдены рядом с установщиком. " +
                                   "Для офлайн-установки распакуйте дистрибутив целиком.";
            }
            else
            {
                _prereqHint.Text = "";
            }
        }

        private void RunNet()
        {
            string installer = Prerequisites.NetInstaller;
            if (string.IsNullOrEmpty(installer))
                return;

            try
            {
                _status.Text = "Установка .NET Framework 4.8, это может занять несколько минут…";
                Application.DoEvents();

                int code = Prerequisites.Run(installer, "/q /norestart");
                RefreshPrerequisites();

                if (code == 0)
                {
                    MessageBox.Show(this, ".NET Framework 4.8 установлен.", "Готово",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (code == 3010)
                {
                    MessageBox.Show(this,
                        "NET Framework 4.8 установлен. Для завершения нужна перезагрузка Windows.",
                        "Нужна перезагрузка", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this,
                        "Установка .NET завершилась с кодом " + code + ".",
                        "Компонент не установлен", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка установки .NET",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _status.Text = "";
            }
        }

        private void RunDriver()
        {
            string installer = Prerequisites.DriverInstaller;
            if (string.IsNullOrEmpty(installer))
                return;

            try
            {
                _status.Text = "Установка драйвера PL2303…";
                Application.DoEvents();

                int code = Prerequisites.Run(installer, "/s");
                Thread.Sleep(1500);
                RefreshPrerequisites();

                if (code == 0 || code == 3010)
                {
                    MessageBox.Show(this,
                        "Драйвер PL2303 установлен. Подключите кабель и нажмите «Подключить» в программе.",
                        "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this,
                        "Установщик драйвера завершился с кодом " + code + ".",
                        "Драйвер не установлен", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка установки драйвера",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _status.Text = "";
            }
        }

        private void Install()
        {
            if (!Prerequisites.Net48Installed)
            {
                MessageBox.Show(this,
                    "Сначала установите .NET Framework 4.8 — кнопка «Установить .NET» выше " +
                    "или запустите Install.cmd из дистрибутива.",
                    "Не хватает компонента", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _status.Text = "Установка…";
                Application.DoEvents();

                InstallEngine.Install(_path.Text, _desktop.Checked);

                if (_run.Checked)
                {
                    string exe = Path.Combine(
                        Path.GetFullPath(_path.Text.Trim()), "MiniHomerTool.exe");
                    Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe) });
                }

                MessageBox.Show(this,
                    "miniHomer Tool установлена.\n\n" + Path.GetFullPath(_path.Text.Trim()),
                    "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);

                Close();
            }
            catch (Exception ex)
            {
                _status.Text = "";
                MessageBox.Show(this, ex.Message, "Установка не выполнена",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
