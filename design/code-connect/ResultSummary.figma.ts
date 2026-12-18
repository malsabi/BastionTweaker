// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=18-391
// source=src/Bastion.App/Controls/ResultSummary.xaml
// component=ResultSummary
import figma from 'figma'
const instance = figma.selectedInstance

const title = instance.getString('Title')
const summary = instance.getString('Summary')
const detail = instance.getString('Detail')

export default {
  example: figma.code`<controls:ResultSummary
    Title="${title}"
    Summary="${summary}"
    Detail="${detail}"
    IsSuccess="True" />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'result-summary',
  metadata: { nestable: true }
}
