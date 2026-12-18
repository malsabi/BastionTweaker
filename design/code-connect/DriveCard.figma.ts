// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-218
// source=src/Bastion.App/Controls/DriveCard.xaml
// component=DriveCard
import figma from 'figma'
const instance = figma.selectedInstance

const name = instance.getString('Name')
const total = instance.getString('Total')
const free = instance.getString('Free')
const used = instance.getString('Used')

// The card reads every text from its DriveCardViewModel (Name, TotalText, FreeText, UsedText).
export default {
  example: figma.code`<!-- ${name}: ${total}, ${used}, ${free} -->
<controls:DriveCard Item="{x:Bind}" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'drive-card',
  metadata: { nestable: true }
}
