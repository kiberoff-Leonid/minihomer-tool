using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniHomerSetup
{
    internal sealed class UninstallForm : Form
    {
        private readonly CheckBox _settings;

        public UninstallForm()
        {
            Text = "Удаление miniHomer Tool";
            ClientSize = new Size(500, 300);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f);

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { /* ignore */ }

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                BackColor = Color.FromArgb(211, 47, 47)
            };

            header.Controls.Add(new Label
            {
                Text = "Удаление miniHomer Tool",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 16f),
                AutoSize = true,
                Left = 24,
                Top = 22
            });

            Controls.Add(header);

            Controls.Add(new Label
            {
                Text = "Программа будет удалена из папки:\n" + InstallEngine.UninstallDirectory,
                Left = 24,
                Top = 96,
                Width = 450,
                Height = 44
            });

            _settings = new CheckBox
            {
                Text = "Удалить настройки и кэш карты",
                Left = 24,
                Top = 152,
                AutoSize = true,
                Checked = false
            };
            Controls.Add(_settings);

            var remove = new Button
            {
                Text = "Удалить",
                Left = 340,
                Top = 238,
                Width = 130,
                Height = 38,
                BackColor = Color.FromArgb(211, 47, 47),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            remove.FlatAppearance.BorderSize = 0;
            remove.Click += (s, e) => Remove();
            Controls.Add(remove);

            var cancel = new Button
            {
                Text = "Отмена",
                Left = 230,
                Top = 238,
                Width = 100,
                Height = 38,
                FlatStyle = FlatStyle.System
            };
            cancel.Click += (s, e) => Close();
            Controls.Add(cancel);

            AcceptButton = remove;
            CancelButton = cancel;
        }

        private void Remove()
        {
            var answer = MessageBox.Show(this,
                "Удалить miniHomer Tool?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
                return;

            try
            {
                InstallEngine.Uninstall(InstallEngine.UninstallDirectory, _settings.Checked);
                MessageBox.Show(this, "miniHomer Tool удалена.", "Готово",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Удаление не выполнено",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
