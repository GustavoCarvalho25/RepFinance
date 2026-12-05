/** Divo components (window.Divo). Inside a house, wrap them in HouseTheme so the house's theme repaints them. */
export interface LogoProps { variant?: 'full' | 'mark' | 'mono'; dark?: boolean; className?: string }
export interface ButtonProps { variant?: 'primary' | 'secondary' | 'text' | 'danger'; size?: 'small'; type?: 'button' | 'submit'; disabled?: boolean; onClick?: () => void; children: React.ReactNode }
export interface FieldProps { label: string; hint?: string; error?: string; id?: string; children: React.ReactElement }
export interface InputProps extends React.InputHTMLAttributes<HTMLInputElement> {}
export interface StatusTagProps { status: 'paid' | 'owing' | 'refund' | 'open' | 'published' | 'closed'; children?: React.ReactNode }
export interface MoneyProps { value: number; tone?: 'paid' | 'owing' | 'refund' }
export interface MetricProps { label: string; value: React.ReactNode; tone?: 'paid' | 'owing' | 'refund' }
export interface PanelProps { title?: string; description?: string; actions?: React.ReactNode; children?: React.ReactNode }
export interface HouseMenuProps { houseName: string; items: string[]; active?: string; onSelect?: (item: string) => void }
export interface CheckProps { done?: boolean; size?: number; label?: string }
export interface HouseThemeProps { theme?: 'ameixa' | 'royal' | 'bebe' | 'terracota' | 'vinho' | 'grafite'; children: React.ReactNode }
