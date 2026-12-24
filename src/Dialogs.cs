// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Vixen420
//
// Abode Night View is free software: you may redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the Free
// Software Foundation, either version 3 of the License, or (at your option) any
// later version. It comes with ABSOLUTELY NO WARRANTY. See the file LICENSE, or
// <https://www.gnu.org/licenses/>, for the full text.

// ============================================================================
//  Abode Night View – the two small windows behind Schedule and Strength
// ----------------------------------------------------------------------------
//  They are here rather than in AbodeNightView.cs so that Audit.exe can compile
//  them and check that their text fits, at every scaling and not only at the one
//  of the machine the check runs on.
// ============================================================================

using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>
/// Every size in the program's windows is written for 100% scaling. WinForms
/// multiplies them by the real scaling, but only for a form that says which
/// scaling they were written for, and says it before its controls are added.
/// Without that the text grows and the boxes around it do not: at 125% the
/// second line of both sentences in the Schedule window was already gone.
/// </summary>
internal static class DialogScale
{
    public static void Begin(Form f)
    {
        f.SuspendLayout();
        f.AutoScaleDimensions = new SizeF(96F, 96F);
        f.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void End(Form f)
    {
        f.ResumeLayout(false);
        f.PerformLayout();
    }
}

// ---------------------------------------------------------------------------
//  The custom range
// ---------------------------------------------------------------------------
/// <summary>
/// Two spin fields and a sentence. Deliberately not a free-text box: the pair
/// of DateTimePickers in HH:mm mode cannot produce 25:70, cannot produce an
/// empty value, and steps with the arrow keys, so there is no format to explain
/// and nothing to validate beyond the one thing the widgets cannot rule out --
/// the two times being equal, which is not a range.
///
/// The sentence under them says what the schedule will DO, recomputed on every
/// keystroke, because 20:00 to 07:00 and 07:00 to 20:00 look almost identical
/// and mean opposite things.
/// </summary>
internal sealed class ScheduleDialog : Form
{
    /// <summary>Whether the schedule was RUNNING when the dialog opened. The
    /// sentence under the two fields used to be computed from a throwaway
    /// schedule that was always active, so opening the dialog with the feature
    /// switched off still read "Off now, until 20:00" -- a countdown to
    /// something that was not going to happen.</summary>
    private readonly bool _wasActive;

    private readonly DateTimePicker _from = new DateTimePicker();
    private readonly DateTimePicker _to = new DateTimePicker();
    private readonly Label _read = new Label();
    private readonly Button _ok = new Button { Text = "OK", DialogResult = DialogResult.OK };

    public ClockTime From { get { return ClockTime.Of(_from.Value); } }
    public ClockTime To { get { return ClockTime.Of(_to.Value); } }

    public ScheduleDialog(NightSchedule current)
    {
        _wasActive = current.Active;
        DialogScale.Begin(this);
        Text = "Abode Night View (Schedule)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(430, 152);

        var lead = new Label
        {
            Text = "Switch the dimming on and off by the clock. A range that crosses " +
                   "midnight is normal.",
            AutoSize = false,
        };
        lead.SetBounds(12, 10, 406, 32);
        Controls.Add(lead);

        var fromLabel = new Label { Text = "On at", AutoSize = true };
        fromLabel.SetBounds(12, 52, 40, 18);
        var toLabel = new Label { Text = "Off at", AutoSize = true };
        toLabel.SetBounds(216, 52, 40, 18);
        Controls.Add(fromLabel); Controls.Add(toLabel);

        Prepare(_from, current.From);
        _from.SetBounds(58, 48, 100, 24);
        Prepare(_to, current.To);
        _to.SetBounds(262, 48, 100, 24);
        Controls.Add(_from); Controls.Add(_to);

        _read.SetBounds(12, 82, 406, 32);
        _read.AutoSize = false;
        Controls.Add(_read);

        _ok.SetBounds(254, 116, 80, 26);
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
        cancel.SetBounds(338, 116, 80, 26);
        Controls.Add(_ok); Controls.Add(cancel);
        AcceptButton = _ok; CancelButton = cancel;

        DialogScale.End(this);
        Sync();
    }

    private void Prepare(DateTimePicker p, ClockTime at)
    {
        p.Format = DateTimePickerFormat.Custom;
        p.CustomFormat = "HH:mm";
        p.ShowUpDown = true;
        p.Value = DateTime.Today.AddMinutes(at.Minutes);
        p.ValueChanged += delegate { Sync(); };
    }

    private void Sync()
    {
        bool degenerate = From.Minutes == To.Minutes;
        _ok.Enabled = !degenerate;
        if (degenerate)
        {
            _read.Text = "Both times are the same, which is not a range. Move one of them.";
            return;
        }
        // Two sentences, and both have to hold whether the schedule is running
        // or not: the first states the range being edited, the second states what
        // the schedule is doing about it at this moment -- which, if it is
        // switched off, is nothing.
        var probe = new NightSchedule { Active = _wasActive, From = From, To = To };
        _read.Text = probe.Plan + " " + probe.Status(DateTime.Now);
    }
}

// ---------------------------------------------------------------------------
//  Custom strength
// ---------------------------------------------------------------------------
internal sealed class StrengthDialog : Form
{
    private readonly TrackBar _bar = new TrackBar();
    private readonly Label _read = new Label();
    private readonly Label _note = new Label();
    public int Value { get { return _bar.Value; } }

    public StrengthDialog(int start)
    {
        DialogScale.Begin(this);
        Text = "Abode Night View (Strength)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
        // The reading sits above the slider and its consequence below it, so
        // the control is between the number it sets and the effect that number
        // has. Both used to be one line above, pipe-separated, which put three
        // readings in a row and left the eye to split them.
        //
        // Narrower than it was, because the width was set by that concatenated
        // line and the longest thing here now is the sentence underneath.
        // The self-test checks that every label fits; this dialog is the one
        // that has moved every time the wording has.
        ClientSize = new Size(290, 158);

        _read.SetBounds(12, 12, 266, 20);
        Controls.Add(_read);

        _bar.SetBounds(12, 38, 266, 45);
        _bar.Minimum = 0; _bar.Maximum = 90; _bar.TickFrequency = 5;
        _bar.Value = Math.Max(0, Math.Min(90, start));
        _bar.ValueChanged += delegate { Sync(); };
        Controls.Add(_bar);

        // Gray, because it is the explanation rather than the setting: the eye
        // should land on the number it came here to change first.
        _note.SetBounds(12, 88, 266, 20);
        _note.ForeColor = SystemColors.GrayText;
        Controls.Add(_note);

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        ok.SetBounds(114, 118, 80, 26);
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
        cancel.SetBounds(198, 118, 80, 26);
        Controls.Add(ok); Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;

        DialogScale.End(this);
        Sync();
    }

    private void Sync()
    {
        // Both strings come from TrayState so the harness reads exactly what
        // the user reads -- these were the last user-visible strings in the
        // program still being formatted at the point of display.
        _read.Text = TrayState.StrengthHeadline(_bar.Value);
        _note.Text = TrayState.StrengthNote(_bar.Value);
    }
}
