using Avalonia.Controls;

namespace GTEX.PosAssistant.Controls;

// Keep native Fluent control templates, keyboard behavior and accessibility.
// Shared classes opt into the central design system automatically.
public class PosButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);
    public PosButton() => Classes.Add("pos");
}

public class PosComboBox : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);
    public PosComboBox() => Classes.Add("pos");
}

public class PosMenuItem : ComboBoxItem
{
    protected override Type StyleKeyOverride => typeof(ComboBoxItem);
    public PosMenuItem() => Classes.Add("pos");
}

public class PosTextBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);
    public PosTextBox() => Classes.Add("pos");
}

public class PosCheckBox : CheckBox
{
    protected override Type StyleKeyOverride => typeof(CheckBox);
    public PosCheckBox() => Classes.Add("pos");
}
