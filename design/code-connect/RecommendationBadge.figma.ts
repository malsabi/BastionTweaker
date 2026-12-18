// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=48-308
// source=src/Bastion.App/Controls/RecommendationBadge.xaml
// component=RecommendationBadge
import figma from 'figma'
const instance = figma.selectedInstance

const value = instance.getEnum('Value', {
  'Keep': 'Keep',
  'Start when needed': 'StartWhenNeeded',
  'Safe to turn off': 'SafeToTurnOff',
  'Your choice': 'YourChoice',
  'Suggested to remove': 'SuggestedToRemove',
})
const label = instance.getEnum('Value', {
  'Keep': 'Keep',
  'Start when needed': 'Start when needed',
  'Safe to turn off': 'Safe to turn off',
  'Your choice': 'Your choice',
  'Suggested to remove': 'Suggested to remove',
})
const showReason = instance.getBoolean('Show reason')
const reason = instance.getString('Reason')

// Mode is the app theme, which theme resources follow; it has no property.
export default {
  example: figma.code`<controls:RecommendationBadge Value="${value}" Label="${label}"${showReason ? figma.code` Reason="${reason}"` : ''} />`,
  imports: ['xmlns:controls="using:Bastion.App.Controls"'],
  id: 'recommendation-badge',
  metadata: { nestable: true }
}
