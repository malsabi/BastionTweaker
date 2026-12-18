// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-351
// source=src/Bastion.App/Controls/CategoryGroup.xaml
// component=CategoryGroup
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const count = instance.getString('Count')
const size = instance.getString('Size')
const expanded = instance.getEnum('Expanded', { 'False': 'False', 'True': 'True' })

// An Expander; Name, CountText, SizeText and IsExpanded come from CategoryGroupViewModel.
export default {
  example: figma.code`<!-- ${name}, ${count}, ${size}, expanded: ${expanded} -->
<controls:CategoryGroup Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'category-group',
  metadata: { nestable: true }
}
