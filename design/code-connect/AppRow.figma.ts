// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=51-428
// source=src/Bastion.App/Controls/AppRow.xaml
// component=AppRow
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const publisher = instance.getString('Publisher')
const suggested = instance.getEnum('Suggested', { 'True': ', suggested to remove', 'False': '' })

// Name, Publisher, size, dates, the recommendation and Uninstall come from
// AppRowViewModel; the icon is the app's own, with the fallback glyph only when it has none.
export default {
  example: figma.code`<!-- ${name} (${publisher})${suggested} -->
<controls:AppRow Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'app-row',
  metadata: { nestable: true }
}
