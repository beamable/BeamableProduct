// AUTO-GENERATED — do not edit manually.
// Run `pnpm sync-components` to regenerate from agentic-portal's custom-elements.json.

export {};

declare global {
  // ---------------------------------------------------------------------------
  // Tag → element type mapping.
  // Gives TypeScript callers correct types for:
  //   document.querySelector('beam-btn')  →  BeamBtnElement
  //   document.createElement('beam-btn')  →  BeamBtnElement
  // ---------------------------------------------------------------------------
  interface HTMLElementTagNameMap {
    'beam-icon': BeamIconElement;
    'beam-checkbox': BeamCheckboxElement;
    'beam-spinner': BeamSpinnerElement;
    'beam-tree-item': BeamTreeItemElement;
    'beam-button': BeamButtonElement;
    'beam-animation': BeamAnimationElement;
    'beam-avatar': BeamAvatarElement;
    'beam-badge': BeamBadgeElement;
    'beam-breadcrumb-item': BeamBreadcrumbItemElement;
    'beam-breadcrumb': BeamBreadcrumbElement;
    'beam-button-group': BeamButtonGroupElement;
    'beam-callout': BeamCalloutElement;
    'beam-card': BeamCardElement;
    'beam-input': BeamInputElement;
    'beam-popup': BeamPopupElement;
    'beam-color-picker': BeamColorPickerElement;
    'beam-tooltip': BeamTooltipElement;
    'beam-copy-button': BeamCopyButtonElement;
    'beam-details': BeamDetailsElement;
    'beam-dialog': BeamDialogElement;
    'beam-divider': BeamDividerElement;
    'beam-drawer': BeamDrawerElement;
    'beam-dropdown-item': BeamDropdownItemElement;
    'beam-dropdown': BeamDropdownElement;
    'beam-format-bytes': BeamFormatBytesElement;
    'beam-format-date': BeamFormatDateElement;
    'beam-format-number': BeamFormatNumberElement;
    'beam-intersection-observer': BeamIntersectionObserverElement;
    'beam-mutation-observer': BeamMutationObserverElement;
    'beam-number-input': BeamNumberInputElement;
    'beam-tag': BeamTagElement;
    'beam-option': BeamOptionElement;
    'beam-select': BeamSelectElement;
    'beam-popover': BeamPopoverElement;
    'beam-progress-bar': BeamProgressBarElement;
    'beam-progress-ring': BeamProgressRingElement;
    'beam-qr-code': BeamQrCodeElement;
    'beam-radio': BeamRadioElement;
    'beam-radio-group': BeamRadioGroupElement;
    'beam-rating': BeamRatingElement;
    'beam-relative-time': BeamRelativeTimeElement;
    'beam-scroller': BeamScrollerElement;
    'beam-resize-observer': BeamResizeObserverElement;
    'beam-skeleton': BeamSkeletonElement;
    'beam-slider': BeamSliderElement;
    'beam-switch': BeamSwitchElement;
    'beam-tab': BeamTabElement;
    'beam-split-panel': BeamSplitPanelElement;
    'beam-tab-panel': BeamTabPanelElement;
    'beam-tab-group': BeamTabGroupElement;
    'beam-textarea': BeamTextareaElement;
    'beam-tree': BeamTreeElement;
    'beam-markdown': BeamMarkdownElement;
    'beam-page': BeamPageElement;
    'beam-table': BeamTableElement;
    'beam-json': BeamJsonElement;
    'beam-page-header': BeamPageHeaderElement;
    'beam-confirm-dialog': BeamConfirmDialogElement;
    'beam-pagination': BeamPaginationElement;
    'beam-toast': BeamToastElement;
    'beam-toast-stack': BeamToastStackElement;
    'beam-code-snippet': BeamCodeSnippetElement;
    'beam-change-bar': BeamChangeBarElement;
    'beam-kpi-card': BeamKpiCardElement;
    'beam-section-label': BeamSectionLabelElement;
    'beam-status-pill': BeamStatusPillElement;
    'beam-icon-tile': BeamIconTileElement;
    'beam-kpi-row': BeamKpiRowElement;
    'beam-card-tree': BeamCardTreeElement;
    'beam-card-tree-item': BeamCardTreeItemElement;
    'beam-tag-input': BeamTagInputElement;
    'beam-date-picker': BeamDatePickerElement;
    'beam-line-chart': BeamLineChartElement;
    'beam-bar-chart': BeamBarChartElement;
    'beam-donut-chart': BeamDonutChartElement;
    'beam-funnel-chart': BeamFunnelChartElement;
    'beam-sankey-chart': BeamSankeyChartElement;
  }

  // ---------------------------------------------------------------------------
  // Per-element interfaces
  // ---------------------------------------------------------------------------
  /**
   * @csspart svg - The internal SVG element.
   * @csspart use - The `<use>` element generated when using `spriteSheet: true`
   * @cssproperty --animation-delay - Sets when the animation will start. [default: 0]
   * @cssproperty --animation-direction - Defines whether or not the animation should play in reverse on alternate cycles. [default: normal]
   * @cssproperty --animation-duration - Defines the length of time that an animation takes to complete one cycle. [default: 1s]
   * @cssproperty --animation-iteration-count - Defines the number of times an animation cycle is played. [default: infinite]
   * @cssproperty --animation-timing - Describes how the animation will progress over one cycle of its duration.
   * @cssproperty --beat-fade-opacity - Set lowest opacity value an icon with `beat-fade` animation will fade to and from.
   * @cssproperty --beat-fade-scale - Set max value that an icon with `beat-fade` animation will scale.
   * @cssproperty --beat-scale - Set max value that an icon with `beat` animation will scale.
   * @cssproperty --bounce-height - Set the max height an icon with `bounce` animation will jump to when bouncing.
   * @cssproperty --bounce-jump-scale-x - Set the icon’s horizontal distortion (“squish”) at the top of the jump.
   * @cssproperty --bounce-jump-scale-y - Set the icon’s vertical distortion (“squish”) at the top of the jump.
   * @cssproperty --bounce-land-scale-x - Set the icon’s horizontal distortion (“squish”) when landing after the jump.
   * @cssproperty --bounce-land-scale-y - Set the icon’s vertical distortion (“squish”) when landing after the jump.
   * @cssproperty --bounce-rebound - Set the amount of rebound an icon with `bounce` animation has when landing after the jump.
   * @cssproperty --bounce-start-scale-x - Set the icon’s horizontal distortion (“squish”) when starting to bounce.
   * @cssproperty --bounce-start-scale-y - Set the icon’s vertical distortion (“squish”) when starting to bounce.
   * @cssproperty --fade-opacity - Set lowest opacity value an icon with `fade` animation will fade to and from.
   * @cssproperty --flip-angle - Set rotation angle of flip for an icon with `flip` animation. A positive angle denotes a clockwise rotation, a negative angle a counter-clockwise one.
   * @cssproperty --flip-x - Set x-coordinate of the vector denoting the axis of rotation (between 0 and 1) for an icon with `flip` animation.
   * @cssproperty --flip-y - Set y-coordinate of the vector denoting the axis of rotation (between 0 and 1) for an icon with `flip` animation.
   * @cssproperty --flip-z - Set z-coordinate of the vector denoting the axis of rotation (between 0 and 1) for an icon with `flip` animation.
   * @cssproperty --primary-color - Sets a duotone icon's primary color. [default: currentColor]
   * @cssproperty --primary-opacity - Sets a duotone icon's primary opacity. [default: 1]
   * @cssproperty --secondary-color - Sets a duotone icon's secondary color. [default: currentColor]
   * @cssproperty --secondary-opacity - Sets a duotone icon's secondary opacity. [default: 0.4]
   * @event wa-load - Emitted when the icon has loaded. When using `spriteSheet: true` this will not emit. (React: `onWaLoad`)
   * @event wa-error - Emitted when the icon fails to load due to an error. When using `spriteSheet: true` this will not emit. (React: `onWaError`)
   */
  interface BeamIconElement extends HTMLElement {
    /** The name of the icon to draw. Available names depend on the icon library being used. */
    name?: string | undefined;
    /**
     * The family of icons to choose from. For Font Awesome Free, valid options include `classic` and `brands`. For Font Awesome Pro subscribers, valid options include, `classic`, `sharp`, `duotone`, `sharp-duotone`, and `brands`. A valid kit code must be present to show pro icons via CDN. You can set `<html data-fa-kit-code="...">` to provide one.
     */
    family?: string;
    /**
     * The name of the icon's variant. For Font Awesome, valid options include `thin`, `light`, `regular`, and `solid` for the `classic` and `sharp` families. Some variants require a Font Awesome Pro subscription. Custom icon libraries may or may not use this property.
     */
    variant?: string;
    /**
     * Sets the width of the icon to match the cropped SVG viewBox. This operates like the Font `fa-width-auto` class.
     * @default false
     */
    autoWidth?: boolean;
    /** Swaps the opacity of duotone icons. @default false */
    swapOpacity?: boolean;
    /**
     * An external URL of an SVG file. Be sure you trust the content you are including, as it will be executed as code and can result in XSS attacks.
     */
    src?: string | undefined;
    /**
     * An alternate description to use for assistive devices. If omitted, the icon will be considered presentational and ignored by assistive devices.
     * @default ''
     */
    label?: string;
    /** The name of a registered custom icon library. @default 'default' */
    library?: string;
    /** Sets the rotation degree of the icon @default 0 */
    rotate?: number;
    /** Sets the flip direction of the icon along the 'x' (horizontal), 'y' (vertical), or 'both' axes. */
    flip?: 'x' | 'y' | 'both' | undefined;
    /** Sets the animation for the icon */
    animation?: unknown;
  }

  /**
   * @slot (default) - The checkbox's label.
   * @slot hint - Text that describes how to use the checkbox. Alternatively, you can use the `hint` attribute.
   * @csspart base - The component's label .
   * @csspart control - The square container that wraps the checkbox's checked state.
   * @csspart checked-icon - The checked icon, a `<wa-icon>` element.
   * @csspart indeterminate-icon - The indeterminate icon, a `<wa-icon>` element.
   * @csspart label - The container that wraps the checkbox's label.
   * @csspart hint - The hint's wrapper.
   * @cssproperty --checked-icon-color - The color of the checked and indeterminate icons.
   * @cssproperty --checked-icon-scale - The size of the checked and indeterminate icons relative to the checkbox.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamCheckboxElement extends HTMLElement {
    input?: unknown;
    /** The name of the checkbox, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** The value of the checkbox, submitted as a name/value pair with form data. */
    value?: string | null;
    /** The checkbox's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** Disables the checkbox. @default false */
    disabled?: boolean;
    /**
     * Draws the checkbox in an indeterminate state. This is usually applied to checkboxes that represents a "select all/none" behavior when associated checkboxes have a mix of checked and unchecked states.
     * @default false
     */
    indeterminate?: boolean;
    /** Draws the checkbox in a checked state. */
    checked?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultChecked?: boolean;
    /** Makes the checkbox a required field. @default false */
    required?: boolean;
    /** The checkbox's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @csspart base - The component's base wrapper.
   * @cssproperty --track-width - The width of the track.
   * @cssproperty --track-color - The color of the track.
   * @cssproperty --indicator-color - The color of the spinner's indicator.
   * @cssproperty --speed - The time it takes for the spinner to complete one animation cycle.
   */
  interface BeamSpinnerElement extends HTMLElement {
    // No public properties defined in CEM.
  }

  /**
   * @slot (default) - The default slot.
   * @slot expand-icon - The icon to show when the tree item is expanded.
   * @slot collapse-icon - The icon to show when the tree item is collapsed.
   * @csspart base - The component's base wrapper.
   * @csspart item - The tree item's container. This element wraps everything except slotted tree item children.
   * @csspart indentation - The tree item's indentation container.
   * @csspart expand-button - The container that wraps the tree item's expand button and spinner.
   * @csspart spinner - The spinner that shows when a lazy tree item is in the loading state.
   * @csspart spinner__base - The spinner's base part.
   * @csspart label - The tree item's label.
   * @csspart children - The container that wraps the tree item's nested children.
   * @csspart checkbox - The checkbox that shows when using multiselect.
   * @csspart checkbox__base - The checkbox's exported `base` part.
   * @csspart checkbox__control - The checkbox's exported `control` part.
   * @csspart checkbox__checked-icon - The checkbox's exported `checked-icon` part.
   * @csspart checkbox__indeterminate-icon - The checkbox's exported `indeterminate-icon` part.
   * @csspart checkbox__label - The checkbox's exported `label` part.
   * @cssproperty --show-duration - The animation duration when expanding tree items. [default: 200ms]
   * @cssproperty --hide-duration - The animation duration when collapsing tree items. [default: 200ms]
   * @event wa-expand - Emitted when the tree item expands. (React: `onWaExpand`)
   * @event wa-after-expand - Emitted after the tree item expands and all animations are complete. (React: `onWaAfterExpand`)
   * @event wa-collapse - Emitted when the tree item collapses. (React: `onWaCollapse`)
   * @event wa-after-collapse - Emitted after the tree item collapses and all animations are complete. (React: `onWaAfterCollapse`)
   * @event wa-lazy-change - Emitted when the tree item's lazy state changes. (React: `onWaLazyChange`)
   * @event wa-lazy-load - Emitted when a lazy item is selected. Use this event to asynchronously load data and append items to the tree before expanding. After appending new items, remove the `lazy` attribute to remove the loading state and update the tree. (React: `onWaLazyLoad`)
   */
  interface BeamTreeItemElement extends HTMLElement {
    /** @default false */
    indeterminate?: boolean;
    /** @default false */
    isLeaf?: boolean;
    /** @default false */
    loading?: boolean;
    /** @default false */
    selectable?: boolean;
    /** Expands the tree item. @default false */
    expanded?: boolean;
    /** Draws the tree item in a selected state. @default false */
    selected?: boolean;
    /** Disables the tree item. @default false */
    disabled?: boolean;
    /** Enables lazy loading behavior. @default false */
    lazy?: boolean;
    defaultSlot?: unknown;
    childrenSlot?: unknown;
    itemElement?: HTMLDivElement;
    childrenContainer?: HTMLDivElement;
    expandButtonSlot?: unknown;
  }

  /**
   * @slot (default) - The button's label.
   * @slot start - An element, such as `<wa-icon>`, placed before the label.
   * @slot end - An element, such as `<wa-icon>`, placed after the label.
   * @csspart base - The component's base wrapper.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart label - The button's label.
   * @csspart end - The container that wraps the `end` slot.
   * @csspart caret - The button's caret icon, a `<wa-icon>` element.
   * @csspart spinner - The spinner that shows when the button is in the loading state.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamButtonElement extends HTMLElement {
    button?: unknown;
    labelSlot?: unknown;
    /** @default false */
    invalid?: boolean;
    /** @default false */
    isIconButton?: boolean;
    /**
     * The button's theme variant. Defaults to `neutral` if not within another element with a variant.
     * @default 'neutral'
     */
    variant?: 'neutral' | 'brand' | 'success' | 'warning' | 'danger';
    /** The button's visual appearance. @default 'accent' */
    appearance?: 'accent' | 'filled' | 'outlined' | 'filled-outlined' | 'plain';
    /** The button's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /**
     * Draws the button with a caret. Used to indicate that the button triggers a dropdown menu or similar behavior.
     * @default false
     */
    withCaret?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `start` element so the server-rendered markup includes the start slot before the component hydrates on the client.
     * @default false
     */
    withStart?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in an `end` element so the server-rendered markup includes the end slot before the component hydrates on the client.
     * @default false
     */
    withEnd?: boolean;
    /** Disables the button. @default false */
    disabled?: boolean;
    /** Draws the button in a loading state. @default false */
    loading?: boolean;
    /** Draws a pill-style button with rounded edges. @default false */
    pill?: boolean;
    /**
     * The type of button. Note that the default value is `button` instead of `submit`, which is opposite of how native `<button>` elements behave. When the type is `submit`, the button will submit the surrounding form.
     * @default 'button'
     */
    type?: 'button' | 'submit' | 'reset';
    /**
     * The name of the button, submitted as a name/value pair with form data, but only when this button is the submitter. This attribute is ignored when `href` is present.
     * @default null
     */
    name?: string | null;
    /**
     * The value of the button, submitted as a pair with the button's name as part of the form data, but only when this button is the submitter. This attribute is ignored when `href` is present.
     */
    value?: string;
    /**
     * When set, the underlying button will be rendered as an `<a>` with this `href` instead of a `<button>`.
     */
    href?: string;
    /** Tells the browser where to open the link. Only used when `href` is present. */
    target?: '_blank' | '_parent' | '_self' | '_top';
    /** When using `href`, this attribute will map to the underlying link's `rel` attribute. */
    rel?: string | undefined;
    /** Tells the browser to download the linked file as this filename. Only used when `href` is present. */
    download?: string | undefined;
    /** Used to override the form owner's `action` attribute. */
    formAction?: string;
    /** Used to override the form owner's `enctype` attribute. */
    formEnctype?: 'application/x-www-form-urlencoded' | 'multipart/form-data' | 'text/plain';
    /** Used to override the form owner's `method` attribute. */
    formMethod?: 'post' | 'get';
    /** Used to override the form owner's `novalidate` attribute. */
    formNoValidate?: boolean;
    /** Used to override the form owner's `target` attribute. */
    formTarget?: '_self' | '_blank' | '_parent' | '_top' | string;
    /** @default false */
    required?: boolean;
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The element to animate. Avoid slotting in more than one element, as subsequent ones will be ignored. To animate multiple elements, either wrap them in a single container or use multiple `<wa-animation>` elements.
   * @event wa-cancel - Emitted when the animation is canceled. (React: `onWaCancel`)
   * @event wa-finish - Emitted when the animation finishes. (React: `onWaFinish`)
   * @event wa-start - Emitted when the animation starts or restarts. (React: `onWaStart`)
   */
  interface BeamAnimationElement extends HTMLElement {
    defaultSlot?: unknown;
    /**
     * The name of the built-in animation to use. For custom animations, use the `keyframes` prop.
     * @default 'none'
     */
    name?: string;
    /**
     * Plays the animation. When omitted, the animation will be paused. This attribute will be automatically removed when the animation finishes or gets canceled.
     * @default false
     */
    play?: boolean;
    /** The number of milliseconds to delay the start of the animation. @default 0 */
    delay?: number;
    /**
     * Determines the direction of playback as well as the behavior when reaching the end of an iteration. [Learn more](https://developer.mozilla.org/en-US/docs/Web/CSS/animation-direction)
     * @default 'normal'
     */
    direction?: unknown;
    /** The number of milliseconds each iteration of the animation takes to complete. @default 1000 */
    duration?: number;
    /**
     * The easing function to use for the animation. This can be a Web Awesome easing function or a custom easing function such as `cubic-bezier(0, 1, .76, 1.14)`.
     * @default 'linear'
     */
    easing?: string;
    /** The number of milliseconds to delay after the active period of an animation sequence. @default 0 */
    endDelay?: number;
    /** Sets how the animation applies styles to its target before and after its execution. @default 'auto' */
    fill?: unknown;
    /**
     * The number of iterations to run before the animation completes. Defaults to `Infinity`, which loops.
     * @default Infinity
     */
    iterations?: number;
    /** The offset at which to start the animation, usually between 0 (start) and 1 (end). @default 0 */
    iterationStart?: number;
    /** The keyframes to use for the animation. If this is set, `name` will be ignored. */
    keyframes?: unknown;
    /**
     * Sets the animation's playback rate. The default is `1`, which plays the animation at a normal speed. Setting this to `2`, for example, will double the animation's speed. A negative value can be used to reverse the animation. This value can be changed without causing the animation to restart.
     * @default 1
     */
    playbackRate?: number;
    /** Gets and sets the current animation time. */
    currentTime?: unknown;
  }

  /**
   * @slot icon - The default icon to use when no image or initials are present. Works best with `<wa-icon>`.
   * @csspart icon - The container that wraps the avatar's icon.
   * @csspart initials - The container that wraps the avatar's initials.
   * @csspart image - The avatar image. Only shown when the `image` attribute is set.
   * @cssproperty --size - The size of the avatar.
   * @event wa-error - The image could not be loaded. This may because of an invalid URL, a temporary network condition, or some unknown cause. (React: `onWaError`)
   */
  interface BeamAvatarElement extends HTMLElement {
    /** The image source to use for the avatar. @default '' */
    image?: string;
    /** A label to use to describe the avatar to assistive devices. @default '' */
    label?: string;
    /**
     * Initials to use as a fallback when no image is available (1-2 characters max recommended).
     * @default ''
     */
    initials?: string;
    /** Indicates how the browser should load the image. @default 'eager' */
    loading?: 'eager' | 'lazy';
    /** The shape of the avatar. @default 'circle' */
    shape?: 'circle' | 'square' | 'rounded';
  }

  /**
   * @slot (default) - The badge's content.
   * @slot start - An element, such as `<wa-icon>`, placed before the label.
   * @slot end - An element, such as `<wa-icon>`, placed after the label.
   * @csspart base - The component's base wrapper.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart end - The container that wraps the `end` slot.
   * @cssproperty --pulse-color - The color of the badge's pulse effect when using `attention="pulse"`.
   */
  interface BeamBadgeElement extends HTMLElement {
    /**
     * The badge's theme variant. Defaults to `brand` if not within another element with a variant.
     * @default 'brand'
     */
    variant?: 'brand' | 'neutral' | 'success' | 'warning' | 'danger';
    /** The badge's visual appearance. @default 'accent' */
    appearance?: 'accent' | 'filled' | 'outlined' | 'filled-outlined';
    /** Draws a pill-style badge with rounded edges. @default false */
    pill?: boolean;
    /** Adds an animation to draw attention to the badge. @default 'none' */
    attention?: 'none' | 'pulse' | 'bounce';
  }

  /**
   * @slot (default) - The breadcrumb item's label.
   * @slot start - An element, such as `<wa-icon>`, placed before the label.
   * @slot end - An element, such as `<wa-icon>`, placed after the label.
   * @slot separator - The separator to use for the breadcrumb item. This will only change the separator for this item. If you want to change it for all items in the group, set the separator on `<wa-breadcrumb>` instead.
   * @csspart label - The breadcrumb item's label.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart end - The container that wraps the `end` slot.
   * @csspart separator - The container that wraps the separator.
   */
  interface BeamBreadcrumbItemElement extends HTMLElement {
    defaultSlot?: unknown;
    /**
     * Optional URL to direct the user to when the breadcrumb item is activated. When set, a link will be rendered internally. When unset, a button will be rendered instead.
     */
    href?: string | undefined;
    /** Tells the browser where to open the link. Only used when `href` is set. */
    target?: '_blank' | '_parent' | '_self' | '_top' | undefined;
    /** The `rel` attribute to use on the link. Only used when `href` is set. @default 'noreferrer noopener' */
    rel?: string;
  }

  /**
   * @slot (default) - One or more breadcrumb items to display.
   * @slot separator - The separator to use between breadcrumb items. Works best with `<wa-icon>`.
   * @csspart base - The component's base wrapper.
   */
  interface BeamBreadcrumbElement extends HTMLElement {
    defaultSlot?: unknown;
    separatorSlot?: unknown;
    /**
     * The label to use for the breadcrumb control. This will not be shown on the screen, but it will be announced by screen readers and other assistive devices to provide more context for users.
     * @default ''
     */
    label?: string;
  }

  /**
   * @slot (default) - One or more `<wa-button>` elements to display in the button group.
   * @csspart base - The component's base wrapper.
   */
  interface BeamButtonGroupElement extends HTMLElement {
    defaultSlot?: unknown;
    /** @default false */
    disableRole?: boolean;
    /** @default false */
    hasOutlined?: boolean;
    /**
     * A label to use for the button group. This won't be displayed on the screen, but it will be announced by assistive devices when interacting with the control and is strongly recommended.
     * @default ''
     */
    label?: string;
    /** The button group's orientation. @default 'horizontal' */
    orientation?: 'horizontal' | 'vertical';
  }

  /**
   * @slot (default) - The callout's main content.
   * @slot icon - An icon to show in the callout. Works best with `<wa-icon>`.
   * @csspart icon - The container that wraps the optional icon.
   * @csspart message - The container that wraps the callout's main content.
   */
  interface BeamCalloutElement extends HTMLElement {
    /**
     * The callout's theme variant. Defaults to `brand` if not within another element with a variant.
     * @default 'brand'
     */
    variant?: 'brand' | 'neutral' | 'success' | 'warning' | 'danger';
    /** The callout's visual appearance. */
    appearance?: 'accent' | 'filled' | 'outlined' | 'plain' | 'filled-outlined';
    /** The callout's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
  }

  /**
   * @slot (default) - The card's main content.
   * @slot header - An optional header for the card.
   * @slot footer - An optional footer for the card.
   * @slot media - An optional media section to render at the start of the card.
   * @slot actions - An optional actions section to render at the end for the horizontal card.
   * @slot header-actions - An optional actions section to render in the header of the vertical card.
   * @slot footer-actions - An optional actions section to render in the footer of the vertical card.
   * @csspart media - The container that wraps the card's media.
   * @csspart header - The container that wraps the card's header.
   * @csspart body - The container that wraps the card's main content.
   * @csspart footer - The container that wraps the card's footer.
   * @cssproperty --spacing - The amount of space around and between sections of the card. Expects a single value. [default: var(--wa-space-l)]
   */
  interface BeamCardElement extends HTMLElement {
    /** The card's visual appearance. @default 'outlined' */
    appearance?: 'accent' | 'filled' | 'outlined' | 'filled-outlined' | 'plain';
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `header` element so the server-rendered markup includes the header before the component hydrates on the client.
     * @default false
     */
    withHeader?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `media` element so the server-rendered markup includes the media before the component hydrates on the client.
     * @default false
     */
    withMedia?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `footer` element so the server-rendered markup includes the footer before the component hydrates on the client.
     * @default false
     */
    withFooter?: boolean;
    /** Renders the card's orientation * @default 'vertical' */
    orientation?: 'horizontal' | 'vertical';
  }

  /**
   * @slot label - The input's label. Alternatively, you can use the `label` attribute.
   * @slot start - An element, such as `<wa-icon>`, placed at the start of the input control.
   * @slot end - An element, such as `<wa-icon>`, placed at the end of the input control.
   * @slot clear-icon - An icon to use in lieu of the default clear icon.
   * @slot show-password-icon - An icon to use in lieu of the default show password icon.
   * @slot hide-password-icon - An icon to use in lieu of the default hide password icon.
   * @slot hint - Text that describes how to use the input. Alternatively, you can use the `hint` attribute.
   * @csspart label - The label
   * @csspart hint - The hint's wrapper.
   * @csspart base - The wrapper being rendered as an input
   * @csspart input - The internal `<input>` control.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart clear-button - The clear button.
   * @csspart password-toggle-button - The password toggle button.
   * @csspart end - The container that wraps the `end` slot.
   * @event wa-clear - Emitted when the clear button is activated. (React: `onWaClear`)
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamInputElement extends HTMLElement {
    input?: unknown;
    /**
     * The type of input. Works the same as a native `<input>` element, but only a subset of types are supported. Defaults to `text`.
     * @default 'text'
     */
    type?: | 'date'
    | 'datetime-local'
    | 'email'
    | 'number'
    | 'password'
    | 'search'
    | 'tel'
    | 'text'
    | 'time'
    | 'url';
    /** The current value of the input, submitted as a name/value pair with form data. */
    value?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: string | null;
    /** The input's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** The input's visual appearance. @default 'outlined' */
    appearance?: 'filled' | 'outlined' | 'filled-outlined';
    /** Draws a pill-style input with rounded edges. @default false */
    pill?: boolean;
    /** The input's label. If you need to display HTML, use the `label` slot instead. @default '' */
    label?: string;
    /** The input's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /** Adds a clear button when the input is not empty. @default false */
    withClear?: boolean;
    /** Placeholder text to show as a hint when the input is empty. @default '' */
    placeholder?: string;
    /** Makes the input readonly. @default false */
    readonly?: boolean;
    /** Adds a button to toggle the password's visibility. Only applies to password types. @default false */
    passwordToggle?: boolean;
    /**
     * Determines whether or not the password is currently visible. Only applies to password input types.
     * @default false
     */
    passwordVisible?: boolean;
    /** Hides the browser's built-in increment/decrement spin buttons for number inputs. @default false */
    withoutSpinButtons?: boolean;
    /** Makes the input a required field. @default false */
    required?: boolean;
    /** A regular expression pattern to validate input against. */
    pattern?: string;
    /** The minimum length of input that will be considered valid. */
    minlength?: number;
    /** The maximum length of input that will be considered valid. */
    maxlength?: number;
    /** The input's minimum value. Only applies to date and number input types. */
    min?: number | string;
    /** The input's maximum value. Only applies to date and number input types. */
    max?: number | string;
    /**
     * Specifies the granularity that the value must adhere to, or the special value `any` which means no stepping is implied, allowing any numeric value. Only applies to date and number input types.
     */
    step?: number | 'any';
    /**
     * Specifies what permission the browser has to provide assistance in filling out form field values. Refer to [this page on MDN](https://developer.mozilla.org/en-US/docs/Web/HTML/Attributes/autocomplete) for available values.
     */
    autocomplete?: string;
    /** Used to customize the label or icon of the Enter key on virtual keyboards. */
    enterkeyhint?: 'enter' | 'done' | 'go' | 'next' | 'previous' | 'search' | 'send';
    /**
     * Tells the browser what type of data will be entered by the user, allowing it to display the appropriate virtual keyboard on supportive devices.
     */
    inputmode?: 'none' | 'text' | 'decimal' | 'numeric' | 'tel' | 'search' | 'email' | 'url';
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /** The name of the input, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** Disables the form control. @default false */
    disabled?: boolean;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The popup's content.
   * @slot anchor - The element the popup will be anchored to. If the anchor lives outside of the popup, you can use the `anchor` attribute or property instead.
   * @csspart arrow - The arrow's container. Avoid setting `top|bottom|left|right` properties, as these values are assigned dynamically as the popup moves. This is most useful for applying a background color to match the popup, and maybe a border or box shadow.
   * @csspart popup - The popup's container. Useful for setting a background color, box shadow, etc.
   * @csspart hover-bridge - The hover bridge element. Only available when the `hover-bridge` option is enabled.
   * @cssproperty --arrow-size - The size of the arrow. Note that an arrow won't be shown unless the `arrow` attribute is used. [default: 6px]
   * @cssproperty --popup-border-width - The width of any custom border applied to the popup. This is used to reposition the arrow to overlap to the inside edge of the popup border.
   * @cssproperty --arrow-color - The color of the arrow. [default: black]
   * @cssproperty --auto-size-available-width - A read-only custom property that determines the amount of width the popup can be before overflowing. Useful for positioning child elements that need to overflow. This property is only available when using `auto-size`.
   * @cssproperty --auto-size-available-height - A read-only custom property that determines the amount of height the popup can be before overflowing. Useful for positioning child elements that need to overflow. This property is only available when using `auto-size`.
   * @cssproperty --show-duration - The show duration to use when applying built-in animation classes. [default: 100ms]
   * @cssproperty --hide-duration - The hide duration to use when applying built-in animation classes. [default: 100ms]
   * @event wa-reposition - Emitted when the popup is repositioned. This event can fire a lot, so avoid putting expensive operations in your listener or consider debouncing it. (React: `onWaReposition`)
   */
  interface BeamPopupElement extends HTMLElement {
    /**
     * A reference to the internal popup container. Useful for animating and styling the popup with JavaScript.
     */
    popup?: HTMLElement;
    /**
     * The element the popup will be anchored to. If the anchor lives outside of the popup, you can provide the anchor element `id`, a DOM element reference, or a `VirtualElement`. If the anchor lives inside the popup, use the `anchor` slot instead.
     */
    anchor?: unknown;
    /**
     * Activates the positioning logic and shows the popup. When this attribute is removed, the positioning logic is torn down and the popup will be hidden.
     * @default false
     */
    active?: boolean;
    /**
     * The preferred placement of the popup. Note that the actual placement will vary as configured to keep the panel inside of the viewport.
     * @default 'top'
     */
    placement?: | 'top'
    | 'top-start'
    | 'top-end'
    | 'bottom'
    | 'bottom-start'
    | 'bottom-end'
    | 'right'
    | 'right-start'
    | 'right-end'
    | 'left'
    | 'left-start'
    | 'left-end';
    /** The bounding box to use for flipping, shifting, and auto-sizing. @default 'viewport' */
    boundary?: 'viewport' | 'scroll';
    /** The distance in pixels from which to offset the panel away from its anchor. @default 0 */
    distance?: number;
    /** The distance in pixels from which to offset the panel along its anchor. @default 0 */
    skidding?: number;
    /**
     * Attaches an arrow to the popup. The arrow's size and color can be customized using the `--arrow-size` and `--arrow-color` custom properties. For additional customizations, you can also target the arrow using `::part(arrow)` in your stylesheet.
     * @default false
     */
    arrow?: boolean;
    /**
     * The placement of the arrow. The default is `anchor`, which will align the arrow as close to the center of the anchor as possible, considering available space and `arrow-padding`. A value of `start`, `end`, or `center` will align the arrow to the start, end, or center of the popover instead.
     * @default 'anchor'
     */
    arrowPlacement?: 'start' | 'end' | 'center' | 'anchor';
    /**
     * The amount of padding between the arrow and the edges of the popup. If the popup has a border-radius, for example, this will prevent it from overflowing the corners.
     * @default 10
     */
    arrowPadding?: number;
    /**
     * When set, placement of the popup will flip to the opposite site to keep it in view. You can use `flipFallbackPlacements` to further configure how the fallback placement is determined.
     * @default false
     */
    flip?: boolean;
    /**
     * If the preferred placement doesn't fit, popup will be tested in these fallback placements until one fits. Must be a string of any number of placements separated by a space, e.g. "top bottom left". If no placement fits, the flip fallback strategy will be used instead.
     * @default ''
     */
    flipFallbackPlacements?: string;
    /**
     * When neither the preferred placement nor the fallback placements fit, this value will be used to determine whether the popup should be positioned using the best available fit based on available space or as it was initially preferred.
     * @default 'best-fit'
     */
    flipFallbackStrategy?: 'best-fit' | 'initial';
    /**
     * The flip boundary describes clipping element(s) that overflow will be checked relative to when flipping. By default, the boundary includes overflow ancestors that will cause the element to be clipped. If needed, you can change the boundary by passing a reference to one or more elements to this property.
     */
    flipBoundary?: globalThis.Element | globalThis.Element[];
    /** The amount of padding, in pixels, to exceed before the flip behavior will occur. @default 0 */
    flipPadding?: number;
    /** Moves the popup along the axis to keep it in view when clipped. @default false */
    shift?: boolean;
    /**
     * The shift boundary describes clipping element(s) that overflow will be checked relative to when shifting. By default, the boundary includes overflow ancestors that will cause the element to be clipped. If needed, you can change the boundary by passing a reference to one or more elements to this property.
     */
    shiftBoundary?: globalThis.Element | globalThis.Element[];
    /** The amount of padding, in pixels, to exceed before the shift behavior will occur. @default 0 */
    shiftPadding?: number;
    /** When set, this will cause the popup to automatically resize itself to prevent it from overflowing. */
    autoSize?: 'horizontal' | 'vertical' | 'both';
    /** Syncs the popup's width or height to that of the anchor element. */
    sync?: 'width' | 'height' | 'both';
    /**
     * The auto-size boundary describes clipping element(s) that overflow will be checked relative to when resizing. By default, the boundary includes overflow ancestors that will cause the element to be clipped. If needed, you can change the boundary by passing a reference to one or more elements to this property.
     */
    autoSizeBoundary?: globalThis.Element | globalThis.Element[];
    /** The amount of padding, in pixels, to exceed before the auto-size behavior will occur. @default 0 */
    autoSizePadding?: number;
    /**
     * When a gap exists between the anchor and the popup element, this option will add a "hover bridge" that fills the gap using an invisible element. This makes listening for events such as `mouseenter` and `mouseleave` more sane because the pointer never technically leaves the element. The hover bridge will only be drawn when the popover is active.
     * @default false
     */
    hoverBridge?: boolean;
  }

  /**
   * @slot label - The color picker's form label. Alternatively, you can use the `label` attribute.
   * @slot hint - The color picker's form hint. Alternatively, you can use the `hint` attribute.
   * @csspart base - The component's base wrapper.
   * @csspart trigger - The color picker's dropdown trigger.
   * @csspart swatches - The container that holds the swatches.
   * @csspart swatch - Each individual swatch.
   * @csspart grid - The color grid.
   * @csspart grid-handle - The color grid's handle.
   * @csspart slider - Hue and opacity sliders.
   * @csspart slider-handle - Hue and opacity slider handles.
   * @csspart hue-slider - The hue slider.
   * @csspart hue-slider-handle - The hue slider's handle.
   * @csspart opacity-slider - The opacity slider.
   * @csspart opacity-slider-handle - The opacity slider's handle.
   * @csspart preview - The preview color.
   * @csspart input - The text input.
   * @csspart eyedropper-button - The eye dropper button.
   * @csspart eyedropper-button__base - The eye dropper button's exported `button` part.
   * @csspart eyedropper-button__start - The eye dropper button's exported `start` part.
   * @csspart eyedropper-button__label - The eye dropper button's exported `label` part.
   * @csspart eyedropper-button__end - The eye dropper button's exported `end` part.
   * @csspart eyedropper-button__caret - The eye dropper button's exported `caret` part.
   * @csspart format-button - The format button.
   * @csspart format-button__base - The format button's exported `button` part.
   * @csspart format-button__start - The format button's exported `start` part.
   * @csspart format-button__label - The format button's exported `label` part.
   * @csspart format-button__end - The format button's exported `end` part.
   * @csspart format-button__caret - The format button's exported `caret` part.
   * @cssproperty --grid-width - The width of the color grid.
   * @cssproperty --grid-height - The height of the color grid.
   * @cssproperty --grid-handle-size - The size of the color grid's handle.
   * @cssproperty --slider-height - The height of the hue and alpha sliders.
   * @cssproperty --slider-handle-size - The diameter of the slider's handle.
   * @event wa-show (React: `onWaShow`)
   * @event wa-after-show (React: `onWaAfterShow`)
   * @event wa-hide (React: `onWaHide`)
   * @event wa-after-hide (React: `onWaAfterHide`)
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamColorPickerElement extends HTMLElement {
    base?: HTMLElement;
    input?: unknown;
    triggerLabel?: HTMLElement;
    triggerButton?: HTMLButtonElement;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
    popup?: unknown;
    previewButton?: HTMLButtonElement;
    trigger?: HTMLButtonElement;
    /**
     * The current value of the color picker. The value's format will vary based the `format` attribute. To get the value in a specific format, use the `getFormattedValue()` method. The value is submitted as a name/value pair with form data.
     */
    value?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: string | null;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /**
     * The color picker's label. This will not be displayed, but it will be announced by assistive devices. If you need to display HTML, you can use the `label` slot` instead.
     * @default ''
     */
    label?: string;
    /** The color picker's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /**
     * The format to use. If opacity is enabled, these will translate to HEXA, RGBA, HSLA, and HSVA respectively. The color picker will accept user input in any format (including CSS color names) and convert it to the desired format.
     * @default 'hex'
     */
    format?: 'hex' | 'rgb' | 'hsl' | 'hsv';
    /** Determines the size of the color picker's trigger @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /**
     * The preferred placement of the color picker's popup. Note that the actual placement will vary as configured to keep the panel inside of the viewport.
     * @default 'bottom-start'
     */
    placement?: | 'top'
    | 'top-start'
    | 'top-end'
    | 'bottom'
    | 'bottom-start'
    | 'bottom-end'
    | 'right'
    | 'right-start'
    | 'right-end'
    | 'left'
    | 'left-start'
    | 'left-end';
    /** Removes the button that lets users toggle between format. @default false */
    withoutFormatToggle?: boolean;
    /** The name of the form control, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** Disables the color picker. @default false */
    disabled?: boolean;
    /**
     * Indicates whether or not the popup is open. You can toggle this attribute to show and hide the popup, or you can use the `show()` and `hide()` methods and this attribute will reflect the popup's open state.
     * @default false
     */
    open?: boolean;
    /**
     * Shows the opacity slider. Enabling this will cause the formatted value to be HEXA, RGBA, or HSLA.
     * @default false
     */
    opacity?: boolean;
    /**
     * By default, values are lowercase. With this attribute, values will be uppercase instead.
     * @default false
     */
    uppercase?: boolean;
    /**
     * One or more predefined color swatches to display as presets in the color picker. Can include any format the color picker can parse, including HEX(A), RGB(A), HSL(A), HSV(A), and CSS color names. Each color must be separated by a semicolon (`;`). Alternatively, you can pass an array of color values or an array of `{ color, label }` objects to this property using JavaScript. When using objects with labels, the label will be used for the swatch's accessible name instead of the raw color value.
     * @default ''
     */
    swatches?: unknown;
    /** Makes the color picker a required field. @default false */
    required?: boolean;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
  }

  /**
   * @slot (default) - The tooltip's default slot where any content should live. Interactive content should be avoided.
   * @csspart base - The component's base wrapper, an `<wa-popup>` element.
   * @csspart base__popup - The popup's exported `popup` part. Use this to target the tooltip's popup container.
   * @csspart base__arrow - The popup's exported `arrow` part. Use this to target the tooltip's arrow.
   * @csspart body - The tooltip's body where its content is rendered.
   * @cssproperty --max-width - The maximum width of the tooltip before its content will wrap.
   * @event wa-show - Emitted when the tooltip begins to show. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the tooltip has shown and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the tooltip begins to hide. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the tooltip has hidden and all animations are complete. (React: `onWaAfterHide`)
   */
  interface BeamTooltipElement extends HTMLElement {
    defaultSlot?: unknown;
    body?: HTMLElement;
    popup?: unknown;
    /**
     * The preferred placement of the tooltip. Note that the actual placement may vary as needed to keep the tooltip inside of the viewport.
     * @default 'top'
     */
    placement?: | 'top'
    | 'top-start'
    | 'top-end'
    | 'right'
    | 'right-start'
    | 'right-end'
    | 'bottom'
    | 'bottom-start'
    | 'bottom-end'
    | 'left'
    | 'left-start'
    | 'left-end';
    /** Disables the tooltip so it won't show when triggered. @default false */
    disabled?: boolean;
    /** The distance in pixels from which to offset the tooltip away from its target. @default 8 */
    distance?: number;
    /**
     * Indicates whether or not the tooltip is open. You can use this in lieu of the show/hide methods.
     * @default false
     */
    open?: boolean;
    /** The distance in pixels from which to offset the tooltip along its target. @default 0 */
    skidding?: number;
    /** The amount of time to wait before showing the tooltip when the user mouses in. @default 150 */
    showDelay?: number;
    /** The amount of time to wait before hiding the tooltip when the user mouses out. @default 0 */
    hideDelay?: number;
    /**
     * Controls how the tooltip is activated. Possible options include `click`, `hover`, `focus`, and `manual`. Multiple options can be passed by separating them with a space. When manual is used, the tooltip must be activated programmatically.
     * @default 'hover focus'
     */
    trigger?: string;
    /** Removes the arrow from the tooltip. @default false */
    withoutArrow?: boolean;
    /** @default null */
    for?: string | null;
    /** @default null */
    anchor?: null | globalThis.Element;
  }

  /**
   * @slot (default) - The trigger element. By default, a copy icon button is rendered so this is optional. If desired, you can slot in a custom element such as `<wa-button>` or `<button>`.
   * @slot copy-icon - The icon to show in the default copy state. Works best with `<wa-icon>`.
   * @slot success-icon - The icon to show when the content is copied. Works best with `<wa-icon>`.
   * @slot error-icon - The icon to show when a copy error occurs. Works best with `<wa-icon>`.
   * @csspart button - The internal `<button>` element.
   * @csspart copy-icon - The container that holds the copy icon.
   * @csspart success-icon - The container that holds the success icon.
   * @csspart error-icon - The container that holds the error icon.
   * @csspart tooltip__base - The tooltip's exported `base` part.
   * @csspart tooltip__base__popup - The tooltip's exported `popup` part.
   * @csspart tooltip__base__arrow - The tooltip's exported `arrow` part.
   * @csspart tooltip__body - The tooltip's exported `body` part.
   * @event wa-copy - Emitted when the data has been copied. (React: `onWaCopy`)
   * @event wa-error - Emitted when the data could not be copied. (React: `onWaError`)
   */
  interface BeamCopyButtonElement extends HTMLElement {
    copyIcon?: unknown;
    successIcon?: unknown;
    errorIcon?: unknown;
    tooltip?: unknown;
    /** @default false */
    isCopying?: boolean;
    /** @default 'rest' */
    status?: 'rest' | 'success' | 'error';
    /** The text value to copy. @default '' */
    value?: string;
    /**
     * An id that references an element in the same document from which data will be copied. If both this and `value` are present, this value will take precedence. By default, the target element's `textContent` will be copied. To copy an attribute, append the attribute name wrapped in square brackets, e.g. `from="el[value]"`. To copy a property, append a dot and the property name, e.g. `from="el.value"`.
     * @default ''
     */
    from?: string;
    /** Disables the copy button. @default false */
    disabled?: boolean;
    /** A custom label to show in the tooltip. @default '' */
    copyLabel?: string;
    /** A custom label to show in the tooltip after copying. @default '' */
    successLabel?: string;
    /** A custom label to show in the tooltip when a copy error occurs. @default '' */
    errorLabel?: string;
    /** The length of time to show feedback before restoring the default trigger. @default 1000 */
    feedbackDuration?: number;
    /** The preferred placement of the tooltip. @default 'top' */
    tooltipPlacement?: 'top' | 'right' | 'bottom' | 'left';
  }

  /**
   * @slot (default) - The details' main content.
   * @slot summary - The details' summary. Alternatively, you can use the `summary` attribute.
   * @slot expand-icon - Optional expand icon to use instead of the default. Works best with `<wa-icon>`.
   * @slot collapse-icon - Optional collapse icon to use instead of the default. Works best with `<wa-icon>`.
   * @csspart base - The inner `<details>` element used to render the component. Styles you apply to the component are automatically applied to this part, so you usually don't need to deal with it unless you need to set the `display` property.
   * @csspart header - The header that wraps both the summary and the expand/collapse icon.
   * @csspart summary - The container that wraps the summary.
   * @csspart icon - The container that wraps the expand/collapse icons.
   * @csspart content - The details content.
   * @cssproperty --spacing - The amount of space around and between the details' content. Expects a single value.
   * @cssproperty --show-duration - The show duration to use when applying built-in animation classes. [default: 200ms]
   * @cssproperty --hide-duration - The hide duration to use when applying built-in animation classes. [default: 200ms]
   * @event wa-show - Emitted when the details opens. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the details opens and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the details closes. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the details closes and all animations are complete. (React: `onWaAfterHide`)
   */
  interface BeamDetailsElement extends HTMLElement {
    details?: unknown;
    header?: HTMLElement;
    body?: HTMLElement;
    expandIconSlot?: unknown;
    /** @default false */
    isAnimating?: boolean;
    /**
     * Indicates whether or not the details is open. You can toggle this attribute to show and hide the details, or you can use the `show()` and `hide()` methods and this attribute will reflect the details' open state.
     * @default false
     */
    open?: boolean;
    /** The summary to show in the header. If you need to display HTML, use the `summary` slot instead. */
    summary?: string;
    /** Groups related details elements. When one opens, others with the same name will close. */
    name?: string;
    /** Disables the details so it can't be toggled. @default false */
    disabled?: boolean;
    /** The element's visual appearance. @default 'outlined' */
    appearance?: 'filled' | 'outlined' | 'filled-outlined' | 'plain';
    /** The location of the expand/collapse icon. @default 'end' */
    iconPlacement?: 'start' | 'end';
  }

  /**
   * @slot (default) - The dialog's main content.
   * @slot label - The dialog's label. Alternatively, you can use the `label` attribute.
   * @slot header-actions - Optional actions to add to the header. Works best with `<wa-button>`.
   * @slot footer - The dialog's footer, usually one or more buttons representing various options.
   * @csspart dialog - The dialog's internal `<dialog>` element.
   * @csspart header - The dialog's header. This element wraps the title and header actions.
   * @csspart header-actions - Optional actions to add to the header. Works best with `<wa-button>`.
   * @csspart title - The dialog's title.
   * @csspart close-button - The close button, a `<wa-button>`.
   * @csspart close-button__base - The close button's exported `base` part.
   * @csspart body - The dialog's body.
   * @csspart footer - The dialog's footer.
   * @cssproperty --spacing - The amount of space around and between the dialog's content.
   * @cssproperty --width - The preferred width of the dialog. Note that the dialog will shrink to accommodate smaller screens.
   * @cssproperty --show-duration - The animation duration when showing the dialog. [default: 200ms]
   * @cssproperty --hide-duration - The animation duration when hiding the dialog. [default: 200ms]
   * @event wa-show - Emitted when the dialog opens. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the dialog opens and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the dialog is requested to close. Calling `event.preventDefault()` will prevent the dialog from closing. You can inspect `event.detail.source` to see which element caused the dialog to close. If the source is the dialog element itself, the user has pressed [[Escape]] or the dialog has been closed programmatically. Avoid using this unless closing the dialog will result in destructive behavior such as data loss. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the dialog closes and all animations are complete. (React: `onWaAfterHide`)
   */
  interface BeamDialogElement extends HTMLElement {
    dialog?: unknown;
    /**
     * Indicates whether or not the dialog is open. Toggle this attribute to show and hide the dialog.
     * @default false
     */
    open?: boolean;
    /**
     * The dialog's label as displayed in the header. You should always include a relevant label, as it is required for proper accessibility. If you need to display HTML, use the `label` slot instead.
     * @default ''
     */
    label?: string;
    /** Disables the header. This will also remove the default close button. @default false */
    withoutHeader?: boolean;
    /** When enabled, the dialog will be closed when the user clicks outside of it. @default false */
    lightDismiss?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `footer` element so the server-rendered markup includes the footer before the component hydrates on the client.
     * @default false
     */
    withFooter?: boolean;
  }

  /**
   * @cssproperty --color - The color of the divider.
   * @cssproperty --width - The width of the divider.
   * @cssproperty --spacing - The spacing of the divider.
   */
  interface BeamDividerElement extends HTMLElement {
    /** Sets the divider's orientation. @default 'horizontal' */
    orientation?: 'horizontal' | 'vertical';
  }

  /**
   * @slot (default) - The drawer's main content.
   * @slot label - The drawer's label. Alternatively, you can use the `label` attribute.
   * @slot header-actions - Optional actions to add to the header. Works best with `<wa-button>`.
   * @slot footer - The drawer's footer, usually one or more buttons representing various options.
   * @csspart dialog - The drawer's internal `<dialog>` element.
   * @csspart header - The drawer's header. This element wraps the title and header actions.
   * @csspart header-actions - Optional actions to add to the header. Works best with `<wa-button>`.
   * @csspart title - The drawer's title.
   * @csspart close-button - The close button, a `<wa-button>`.
   * @csspart close-button__base - The close button's exported `base` part.
   * @csspart body - The drawer's body.
   * @csspart footer - The drawer's footer.
   * @cssproperty --spacing - The amount of space around and between the drawer's content.
   * @cssproperty --size - The preferred size of the drawer. This will be applied to the drawer's width or height depending on its `placement`. Note that the drawer will shrink to accommodate smaller screens.
   * @cssproperty --show-duration - The animation duration when showing the drawer. [default: 200ms]
   * @cssproperty --hide-duration - The animation duration when hiding the drawer. [default: 200ms]
   * @event wa-show - Emitted when the drawer opens. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the drawer opens and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the drawer is requesting to close. Calling `event.preventDefault()` will prevent the drawer from closing. You can inspect `event.detail.source` to see which element caused the drawer to close. If the source is the drawer element itself, the user has pressed [[Escape]] or the drawer has been closed programmatically. Avoid using this unless closing the drawer will result in destructive behavior such as data loss. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the drawer closes and all animations are complete. (React: `onWaAfterHide`)
   */
  interface BeamDrawerElement extends HTMLElement {
    drawer?: unknown;
    /**
     * Indicates whether or not the drawer is open. Toggle this attribute to show and hide the drawer.
     * @default false
     */
    open?: boolean;
    /**
     * The drawer's label as displayed in the header. You should always include a relevant label, as it is required for proper accessibility. If you need to display HTML, use the `label` slot instead.
     * @default ''
     */
    label?: string;
    /** The direction from which the drawer will open. @default 'end' */
    placement?: 'top' | 'end' | 'bottom' | 'start';
    /** Disables the header. This will also remove the default close button. @default false */
    withoutHeader?: boolean;
    /** When enabled, the drawer will be closed when the user clicks outside of it. @default true */
    lightDismiss?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `footer` element so the server-rendered markup includes the footer before the component hydrates on the client.
     * @default false
     */
    withFooter?: boolean;
    /**
     * Exposes the internal modal utility that controls focus trapping. To temporarily disable focus trapping and allow third-party modals spawned from an active Shoelace modal, call `modal.activateExternal()` when the third-party modal opens. Upon closing, call `modal.deactivateExternal()` to restore Shoelace's focus trapping.
     */
    modal?: unknown;
  }

  /**
   * @slot (default) - The dropdown item's label.
   * @slot icon - An optional icon to display before the label.
   * @slot details - Additional content or details to display after the label.
   * @slot submenu - Submenu items, typically `<wa-dropdown-item>` elements, to create a nested menu.
   * @csspart checkmark - The checkmark icon (a `<wa-icon>` element) when the item is a checkbox.
   * @csspart icon - The container for the icon slot.
   * @csspart label - The container for the label slot.
   * @csspart details - The container for the details slot.
   * @csspart submenu-icon - The submenu indicator icon (a `<wa-icon>` element).
   * @csspart submenu - The submenu container.
   */
  interface BeamDropdownItemElement extends HTMLElement {
    submenuElement?: HTMLDivElement;
    /** The type of menu item to render. @default 'default' */
    variant?: 'danger' | 'default';
    /**
     * An optional value for the menu item. This is useful for determining which item was selected when listening to the dropdown's `wa-select` event.
     */
    value?: string;
    /** Set to `checkbox` to make the item a checkbox. @default 'normal' */
    type?: 'normal' | 'checkbox';
    /** Set to true to check the dropdown item. Only valid when `type` is `checkbox`. @default false */
    checked?: boolean;
    /** Disables the dropdown item. @default false */
    disabled?: boolean;
    /** Whether the submenu is currently open. @default false */
    submenuOpen?: boolean;
  }

  /**
   * @slot (default) - The dropdown's items, typically `<wa-dropdown-item>` elements.
   * @slot trigger - The element that triggers the dropdown, such as a `<wa-button>` or `<button>`.
   * @csspart base - The component's host element.
   * @csspart menu - The dropdown menu container.
   * @cssproperty --show-duration - The duration of the show animation.
   * @cssproperty --hide-duration - The duration of the hide animation.
   * @event wa-show - Emitted when the dropdown is about to show. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the dropdown has been shown. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the dropdown is about to hide. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the dropdown has been hidden. (React: `onWaAfterHide`)
   * @event wa-select - Emitted when an item in the dropdown is selected. (React: `onWaSelect`)
   */
  interface BeamDropdownElement extends HTMLElement {
    defaultSlot?: unknown;
    /** Opens or closes the dropdown. @default false */
    open?: boolean;
    /** The dropdown's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /**
     * The placement of the dropdown menu in reference to the trigger. The menu will shift to a more optimal location if the preferred placement doesn't have enough room.
     * @default 'bottom-start'
     */
    placement?: | 'top'
    | 'top-start'
    | 'top-end'
    | 'bottom'
    | 'bottom-start'
    | 'bottom-end'
    | 'right'
    | 'right-start'
    | 'right-end'
    | 'left'
    | 'left-start'
    | 'left-end';
    /** The distance of the dropdown menu from its trigger. @default 0 */
    distance?: number;
    /** The offset of the dropdown menu along its trigger. @default 0 */
    skidding?: number;
  }

  interface BeamFormatBytesElement extends HTMLElement {
    /** The number to format in bytes. @default 0 */
    value?: number;
    /** The type of unit to display. @default 'byte' */
    unit?: 'byte' | 'bit';
    /** Determines how to display the result, e.g. "100 bytes", "100 b", or "100b". @default 'short' */
    display?: 'long' | 'short' | 'narrow';
  }

  interface BeamFormatDateElement extends HTMLElement {
    /**
     * The date/time to format. If not set, the current date and time will be used. When passing a string, it's strongly recommended to use the ISO 8601 format to ensure timezones are handled correctly. To convert a date to this format in JavaScript, use [`date.toISOString()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Date/toISOString).
     * @default new Date()
     */
    date?: Date | string;
    /** The format for displaying the weekday. */
    weekday?: 'narrow' | 'short' | 'long';
    /** The format for displaying the era. */
    era?: 'narrow' | 'short' | 'long';
    /** The format for displaying the year. */
    year?: 'numeric' | '2-digit';
    /** The format for displaying the month. */
    month?: 'numeric' | '2-digit' | 'narrow' | 'short' | 'long';
    /** The format for displaying the day. */
    day?: 'numeric' | '2-digit';
    /** The format for displaying the hour. */
    hour?: 'numeric' | '2-digit';
    /** The format for displaying the minute. */
    minute?: 'numeric' | '2-digit';
    /** The format for displaying the second. */
    second?: 'numeric' | '2-digit';
    /** The format for displaying the time. */
    timeZoneName?: 'short' | 'long';
    /** The time zone to express the time in. */
    timeZone?: string;
    /** The format for displaying the hour. @default 'auto' */
    hourFormat?: 'auto' | '12' | '24';
  }

  interface BeamFormatNumberElement extends HTMLElement {
    /** The number to format. @default 0 */
    value?: number;
    /** The formatting style to use. @default 'decimal' */
    type?: 'currency' | 'decimal' | 'percent';
    /** Turns off grouping separators. @default false */
    withoutGrouping?: boolean;
    /**
     * The [ISO 4217](https://en.wikipedia.org/wiki/ISO_4217) currency code to use when formatting.
     * @default 'USD'
     */
    currency?: string;
    /** How to display the currency. @default 'symbol' */
    currencyDisplay?: 'symbol' | 'narrowSymbol' | 'code' | 'name';
    /** The minimum number of integer digits to use. Possible values are 1-21. */
    minimumIntegerDigits?: number;
    /** The minimum number of fraction digits to use. Possible values are 0-100. */
    minimumFractionDigits?: number;
    /** The maximum number of fraction digits to use. Possible values are 0-100. */
    maximumFractionDigits?: number;
    /** The minimum number of significant digits to use. Possible values are 1-21. */
    minimumSignificantDigits?: number;
    /** The maximum number of significant digits to use,. Possible values are 1-21. */
    maximumSignificantDigits?: number;
  }

  /**
   * @slot (default) - Elements to track. Only immediate children of the host are monitored.
   * @event wa-intersect - Fired when a tracked element begins or ceases intersecting. (React: `onWaIntersect`)
   */
  interface BeamIntersectionObserverElement extends HTMLElement {
    /** Element ID to define the viewport boundaries for tracked targets. @default null */
    root?: string | null;
    /** Offset space around the root boundary. Accepts values like CSS margin syntax. @default '0px' */
    rootMargin?: string;
    /**
     * One or more space-separated values representing visibility percentages that trigger the observer callback.
     * @default '0'
     */
    threshold?: string;
    /**
     * CSS class applied to elements during intersection. Automatically removed when elements leave the viewport, enabling pure CSS styling based on visibility state.
     * @default ''
     */
    intersectClass?: string;
    /** If enabled, observation ceases after initial intersection. @default false */
    once?: boolean;
    /** Deactivates the intersection observer functionality. @default false */
    disabled?: boolean;
  }

  /**
   * @slot (default) - The content to watch for mutations.
   * @event wa-mutation - Emitted when a mutation occurs. (React: `onWaMutation`)
   */
  interface BeamMutationObserverElement extends HTMLElement {
    /**
     * Watches for changes to attributes. To watch only specific attributes, separate them by a space, e.g. `attr="class id title"`. To watch all attributes, use `*`.
     */
    attr?: string;
    /**
     * Indicates whether or not the attribute's previous value should be recorded when monitoring changes.
     * @default false
     */
    attrOldValue?: boolean;
    /** Watches for changes to the character data contained within the node. @default false */
    charData?: boolean;
    /** Indicates whether or not the previous value of the node's text should be recorded. @default false */
    charDataOldValue?: boolean;
    /** Watches for the addition or removal of new child nodes. @default false */
    childList?: boolean;
    /** Disables the observer. @default false */
    disabled?: boolean;
  }

  /**
   * @slot label - The input's label. Alternatively, you can use the `label` attribute.
   * @slot start - An element, such as `<wa-icon>`, placed at the start of the input control.
   * @slot end - An element, such as `<wa-icon>`, placed at the end of the input control (before steppers).
   * @slot increment-icon - An icon to use in lieu of the default increment icon.
   * @slot decrement-icon - An icon to use in lieu of the default decrement icon.
   * @slot hint - Text that describes how to use the input. Alternatively, you can use the `hint` attribute.
   * @csspart label - The label element.
   * @csspart form-control-label - Alias for the label element.
   * @csspart hint - The hint element.
   * @csspart base - The wrapper containing the input and steppers.
   * @csspart input - The internal `<input>` control.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart end - The container that wraps the `end` slot.
   * @csspart stepper - Both stepper buttons (for shared styling).
   * @csspart stepper-increment - The increment (+) button on the end side.
   * @csspart stepper-decrement - The decrement (-) button on the start side.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamNumberInputElement extends HTMLElement {
    input?: unknown;
    /** The current value of the input, submitted as a name/value pair with form data. */
    value?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: string | null;
    /** The input's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** The input's visual appearance. @default 'outlined' */
    appearance?: 'filled' | 'outlined' | 'filled-outlined';
    /** Draws a pill-style input with rounded edges. @default false */
    pill?: boolean;
    /** The input's label. If you need to display HTML, use the `label` slot instead. @default '' */
    label?: string;
    /** The input's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /** Placeholder text to show as a hint when the input is empty. @default '' */
    placeholder?: string;
    /** Makes the input readonly. @default false */
    readonly?: boolean;
    /** Makes the input a required field. @default false */
    required?: boolean;
    /** The input's minimum value. */
    min?: number;
    /** The input's maximum value. */
    max?: number;
    /**
     * Specifies the granularity that the value must adhere to, or the special value `any` which means no stepping is implied, allowing any numeric value.
     * @default 1
     */
    step?: number | 'any';
    /** Hides the increment/decrement stepper buttons. @default false */
    withoutSteppers?: boolean;
    /**
     * Specifies what permission the browser has to provide assistance in filling out form field values. Refer to [this page on MDN](https://developer.mozilla.org/en-US/docs/Web/HTML/Attributes/autocomplete) for available values.
     */
    autocomplete?: string;
    /** Used to customize the label or icon of the Enter key on virtual keyboards. */
    enterkeyhint?: 'enter' | 'done' | 'go' | 'next' | 'previous' | 'search' | 'send';
    /**
     * Tells the browser what type of data will be entered by the user, allowing it to display the appropriate virtual keyboard on supportive devices.
     * @default 'numeric'
     */
    inputmode?: 'numeric' | 'decimal';
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /** The name of the input, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** Disables the form control. @default false */
    disabled?: boolean;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The tag's content.
   * @csspart base - The component's base wrapper.
   * @csspart content - The tag's content.
   * @csspart remove-button - The tag's remove button, a `<wa-button>`.
   * @csspart remove-button__base - The remove button's exported `base` part.
   * @event wa-remove - Emitted when the remove button is activated. (React: `onWaRemove`)
   */
  interface BeamTagElement extends HTMLElement {
    /**
     * The tag's theme variant. Defaults to `neutral` if not within another element with a variant.
     * @default 'neutral'
     */
    variant?: 'brand' | 'neutral' | 'success' | 'warning' | 'danger';
    /** The tag's visual appearance. @default 'filled-outlined' */
    appearance?: 'accent' | 'filled' | 'outlined' | 'filled-outlined';
    /** The tag's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** Draws a pill-style tag with rounded edges. @default false */
    pill?: boolean;
    /** Makes the tag removable and shows a remove button. @default false */
    withRemove?: boolean;
  }

  /**
   * @slot (default) - The option's label.
   * @slot start - An element, such as `<wa-icon>`, placed before the label.
   * @slot end - An element, such as `<wa-icon>`, placed after the label.
   * @csspart checked-icon - The checked icon, a `<wa-icon>` element.
   * @csspart label - The option's label.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart end - The container that wraps the `end` slot.
   */
  interface BeamOptionElement extends HTMLElement {
    defaultSlot?: unknown;
    /** @default false */
    current?: boolean;
    /**
     * The option's value. When selected, the containing form control will receive this value. The value must be unique from other options in the same group. Values may not contain spaces, as spaces are used as delimiters when listing multiple values.
     * @default ''
     */
    value?: string;
    /** Draws the option in a disabled state, preventing selection. @default false */
    disabled?: boolean;
    /** Selects an option initially. @default false */
    defaultSelected?: boolean;
    /**
     * The option’s plain text label. Usually automatically generated, but can be useful to provide manually for cases involving complex content.
     */
    label?: string;
    /** The default label, generated from the element contents. Will be equal to `label` in most cases. */
    defaultLabel?: string;
  }

  /**
   * @slot (default) - The listbox options. Must be `<wa-option>` elements. You can use `<wa-divider>` to group items visually.
   * @slot label - The input's label. Alternatively, you can use the `label` attribute.
   * @slot start - An element, such as `<wa-icon>`, placed at the start of the combobox.
   * @slot end - An element, such as `<wa-icon>`, placed at the end of the combobox.
   * @slot clear-icon - An icon to use in lieu of the default clear icon.
   * @slot expand-icon - The icon to show when the control is expanded and collapsed. Rotates on open and close.
   * @slot hint - Text that describes how to use the input. Alternatively, you can use the `hint` attribute.
   * @csspart form-control - The form control that wraps the label, input, and hint.
   * @csspart form-control-label - The label's wrapper.
   * @csspart form-control-input - The select's wrapper.
   * @csspart hint - The hint's wrapper.
   * @csspart combobox - The container the wraps the start, end, value, clear icon, and expand button.
   * @csspart start - The container that wraps the `start` slot.
   * @csspart end - The container that wraps the `end` slot.
   * @csspart display-input - The element that displays the selected option's label, an `<input>` element.
   * @csspart listbox - The listbox container where options are slotted.
   * @csspart tags - The container that houses option tags when `multiselect` is used.
   * @csspart tag - The individual tags that represent each multiselect option.
   * @csspart tag__content - The tag's content part.
   * @csspart tag__remove-button - The tag's remove button.
   * @csspart tag__remove-button__base - The tag's remove button base part.
   * @csspart clear-button - The clear button.
   * @csspart expand-icon - The container that wraps the expand icon.
   * @cssproperty --show-duration - The duration of the show animation. [default: 100ms]
   * @cssproperty --hide-duration - The duration of the hide animation. [default: 100ms]
   * @cssproperty --tag-max-size - When using `multiple`, the max size of tags before their content is truncated. [default: 10ch]
   * @event wa-clear - Emitted when the control's value is cleared. (React: `onWaClear`)
   * @event wa-show - Emitted when the select's menu opens. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the select's menu opens and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the select's menu closes. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the select's menu closes and all animations are complete. (React: `onWaAfterHide`)
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamSelectElement extends HTMLElement {
    /** @default false */
    withoutSearch?: boolean;
    popup?: unknown;
    combobox?: unknown;
    displayInput?: HTMLInputElement;
    valueInput?: HTMLInputElement;
    listbox?: unknown;
    /** Where to anchor native constraint validation */
    validationTarget?: undefined | HTMLElement;
    /** @default '' */
    displayLabel?: string;
    currentOption?: unknown;
    /** @default [] */
    selectedOptions?: unknown;
    /** The name of the select, submitted as a name/value pair with form data. @default '' */
    name?: string | null;
    defaultValue?: unknown;
    /** The select's value. This will be a string for single select or an array for multi-select. */
    value?: unknown;
    /** The select's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** Placeholder text to show as a hint when the select is empty. @default '' */
    placeholder?: string;
    /** Allows more than one option to be selected. @default false */
    multiple?: boolean;
    /**
     * The maximum number of selected options to show when `multiple` is true. After the maximum, "+n" will be shown to indicate the number of additional items that are selected. Set to 0 to remove the limit.
     * @default 3
     */
    maxOptionsVisible?: number;
    /** Disables the select control. @default false */
    disabled?: boolean;
    /** Adds a clear button when the select is not empty. @default false */
    withClear?: boolean;
    /**
     * Indicates whether or not the select is open. You can toggle this attribute to show and hide the menu, or you can use the `show()` and `hide()` methods and this attribute will reflect the select's open state.
     * @default false
     */
    open?: boolean;
    /** The select's visual appearance. @default 'outlined' */
    appearance?: 'filled' | 'outlined' | 'filled-outlined';
    /** Draws a pill-style select with rounded edges. @default false */
    pill?: boolean;
    /** The select's label. If you need to display HTML, use the `label` slot instead. @default '' */
    label?: string;
    /**
     * The preferred placement of the select's menu. Note that the actual placement may vary as needed to keep the listbox inside of the viewport.
     * @default 'bottom'
     */
    placement?: 'top' | 'bottom';
    /** The select's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /** The select's required attribute. @default false */
    required?: boolean;
    /**
     * A function that customizes the tags to be rendered when multiple=true. The first argument is the option, the second is the current tag's index.  The function should return either a Lit TemplateResult or a string containing trusted HTML of the symbol to render at the specified value.
     */
    getTag?: unknown;
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
  }

  /**
   * @slot (default) - The popover's content. Interactive elements such as buttons and links are supported.
   * @csspart dialog - The native dialog element that contains the popover content.
   * @csspart body - The popover's body where its content is rendered.
   * @csspart popup - The internal `<wa-popup>` element that positions the popover.
   * @csspart popup__popup - The popup's exported `popup` part. Use this to target the popover's popup container.
   * @csspart popup__arrow - The popup's exported `arrow` part. Use this to target the popover's arrow.
   * @cssproperty --arrow-size - The size of the tiny arrow that points to the popover (set to zero to remove). [default: 0.375rem]
   * @cssproperty --max-width - The maximum width of the popover's body content. [default: 25rem]
   * @cssproperty --show-duration - The speed of the show animation. [default: 100ms]
   * @cssproperty --hide-duration - The speed of the hide animation. [default: 100ms]
   * @event wa-show - Emitted when the popover begins to show. Canceling this event will stop the popover from showing. (React: `onWaShow`)
   * @event wa-after-show - Emitted after the popover has shown and all animations are complete. (React: `onWaAfterShow`)
   * @event wa-hide - Emitted when the popover begins to hide. Canceling this event will stop the popover from hiding. (React: `onWaHide`)
   * @event wa-after-hide - Emitted after the popover has hidden and all animations are complete. (React: `onWaAfterHide`)
   */
  interface BeamPopoverElement extends HTMLElement {
    dialog?: unknown;
    body?: HTMLElement;
    popup?: unknown;
    /** @default null */
    anchor?: null | globalThis.Element;
    /**
     * The preferred placement of the popover. Note that the actual placement may vary as needed to keep the popover inside of the viewport.
     * @default 'top'
     */
    placement?: | 'top'
    | 'top-start'
    | 'top-end'
    | 'right'
    | 'right-start'
    | 'right-end'
    | 'bottom'
    | 'bottom-start'
    | 'bottom-end'
    | 'left'
    | 'left-start'
    | 'left-end';
    /** Shows or hides the popover. @default false */
    open?: boolean;
    /** The distance in pixels from which to offset the popover away from its target. @default 8 */
    distance?: number;
    /** The distance in pixels from which to offset the popover along its target. @default 0 */
    skidding?: number;
    /**
     * The ID of the popover's anchor element. This must be an interactive/focusable element such as a button.
     * @default null
     */
    for?: string | null;
    /** Removes the arrow from the popover. @default false */
    withoutArrow?: boolean;
  }

  /**
   * @slot (default) - A label to show inside the progress indicator.
   * @csspart base - The component's base wrapper.
   * @csspart indicator - The progress bar's indicator.
   * @csspart label - The progress bar's label.
   * @cssproperty --track-height - The color of the track. [default: 1rem]
   * @cssproperty --track-color - The color of the track. [default: var(--wa-color-neutral-fill-normal)]
   * @cssproperty --indicator-color - The color of the indicator. [default: var(--wa-color-brand-fill-loud)]
   */
  interface BeamProgressBarElement extends HTMLElement {
    /** The current progress as a percentage, 0 to 100. @default 0 */
    value?: number;
    /**
     * When true, percentage is ignored, the label is hidden, and the progress bar is drawn in an indeterminate state.
     * @default false
     */
    indeterminate?: boolean;
    /** A custom label for assistive devices. @default '' */
    label?: string;
  }

  /**
   * @slot (default) - A label to show inside the ring.
   * @csspart base - The component's base wrapper.
   * @csspart label - The progress ring label.
   * @csspart track - The progress ring's track.
   * @csspart indicator - The progress ring's indicator.
   * @cssproperty --size - The diameter of the progress ring (cannot be a percentage).
   * @cssproperty --track-width - The width of the track.
   * @cssproperty --track-color - The color of the track.
   * @cssproperty --indicator-width - The width of the indicator. Defaults to the track width.
   * @cssproperty --indicator-color - The color of the indicator.
   * @cssproperty --indicator-transition-duration - The duration of the indicator's transition when the value changes.
   */
  interface BeamProgressRingElement extends HTMLElement {
    indicator?: unknown;
    indicatorOffset?: string;
    /** The current progress as a percentage, 0 to 100. @default 0 */
    value?: number;
    /** A custom label for assistive devices. @default '' */
    label?: string;
  }

  /**
   * @csspart base - The component's base wrapper.
   */
  interface BeamQrCodeElement extends HTMLElement {
    canvas?: HTMLElement;
    /** The QR code's value. @default '' */
    value?: string;
    /**
     * The label for assistive devices to announce. If unspecified, the value will be used instead.
     * @default ''
     */
    label?: string;
    /** The size of the QR code, in pixels. @default 128 */
    size?: number;
    /** The fill color. This can be any valid CSS color, but not a CSS custom property. @default '' */
    fill?: string;
    /**
     * The background color. This can be any valid CSS color or `transparent`. It cannot be a CSS custom property.
     * @default ''
     */
    background?: string;
    /** The edge radius of each module. Must be between 0 and 0.5. @default 0 */
    radius?: number;
    /**
     * The level of error correction to use. [Learn more](https://www.qrcode.com/en/about/error_correction.html)
     * @default 'H'
     */
    errorCorrection?: 'L' | 'M' | 'Q' | 'H';
  }

  /**
   * @slot (default) - The radio's label.
   * @csspart control - The circular container that wraps the radio's checked state.
   * @csspart checked-icon - The checked icon.
   * @csspart label - The container that wraps the radio's label.
   * @cssproperty --checked-icon-color - The color of the checked icon.
   * @cssproperty --checked-icon-scale - The size of the checked icon relative to the radio.
   */
  interface BeamRadioElement extends HTMLElement {
    /** @default false */
    checked?: boolean;
    /** The radio's value. When selected, the radio group will receive this value. */
    value?: string;
    /** The radio's visual appearance. @default 'default' */
    appearance?: 'default' | 'button';
    /**
     * The radio's size. When used inside a radio group, the size will be determined by the radio group's size, which will override this attribute.
     */
    size?: 'small' | 'medium' | 'large';
    /** Disables the radio. @default false */
    disabled?: boolean;
    /** The name of the input, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** @default false */
    required?: boolean;
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The default slot where `<wa-radio>` elements are placed.
   * @slot label - The radio group's label. Required for proper accessibility. Alternatively, you can use the `label` attribute.
   * @slot hint - Text that describes how to use the radio group. Alternatively, you can use the `hint` attribute.
   * @csspart form-control - The form control that wraps the label, input, and hint.
   * @csspart form-control-label - The label's wrapper.
   * @csspart form-control-input - The input's wrapper.
   * @csspart radios - The wrapper than surrounds radio items, styled as a flex container by default.
   * @csspart hint - The hint's wrapper.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamRadioGroupElement extends HTMLElement {
    defaultSlot?: unknown;
    /**
     * The radio group's label. Required for proper accessibility. If you need to display HTML, use the `label` slot instead.
     * @default ''
     */
    label?: string;
    /** The radio groups's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /** The name of the radio group, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** Disables the radio group and all child radios. @default false */
    disabled?: boolean;
    /** The orientation in which to show radio items. @default 'vertical' */
    orientation?: 'horizontal' | 'vertical';
    /** The current value of the radio group, submitted as a name/value pair with form data. */
    value?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: string | null;
    /** The radio group's size. When present, this size will be applied to all `<wa-radio>` items inside. */
    size?: 'small' | 'medium' | 'large';
    /** Ensures a child radio is checked before allowing the containing form to submit. @default false */
    required?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /**
     * We use the first available radio as the validationTarget similar to native HTML that shows the validation popup on the first radio element.
     */
    validationTarget?: undefined | HTMLElement;
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
  }

  /**
   * @csspart base - The component's base wrapper.
   * @cssproperty --symbol-color - The inactive color for symbols.
   * @cssproperty --symbol-color-active - The active color for symbols.
   * @cssproperty --symbol-spacing - The spacing to use around symbols.
   * @event wa-hover - Emitted when the user hovers over a value. The `phase` property indicates when hovering starts, moves to a new value, or ends. The `value` property tells what the rating's value would be if the user were to commit to the hovered value. (React: `onWaHover`)
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamRatingElement extends HTMLElement {
    /** The name of the rating, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** A label that describes the rating to assistive devices. @default '' */
    label?: string;
    /** The current rating. @default 0 */
    value?: number;
    /** The default value of the form control. Used to reset the rating to its initial value. @default 0 */
    defaultValue?: number;
    /** The highest rating to show. @default 5 */
    max?: number;
    /**
     * The precision at which the rating will increase and decrease. For example, to allow half-star ratings, set this attribute to `0.5`.
     * @default 1
     */
    precision?: number;
    /** Makes the rating readonly. @default false */
    readonly?: boolean;
    /** Disables the rating. @default false */
    disabled?: boolean;
    /** Makes the rating a required field. @default false */
    required?: boolean;
    /**
     * A function that customizes the symbol to be rendered. The first and only argument is the rating's current value. The function should return a string containing trusted HTML of the symbol to render at the specified value. Works well with `<wa-icon>` elements.
     */
    getSymbol?: unknown;
    /** The component's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @cssproperty --beam-rt-popover-bg - Background of the popover panel.
   * @cssproperty --beam-rt-popover-border - Border color of the popover panel.
   * @cssproperty --beam-rt-popover-color - Text color inside the popover.
   * @cssproperty --beam-rt-anchor-underline - Color of the dashed underline shown under the time when the popover is enabled. Defaults to a muted text color.
   * @cssproperty --beam-rt-anchor-underline-hover - Underline color on hover/focus.
   * @cssproperty --beam-rt-anchor-hover-bg - Background color on hover/focus.
   */
  interface BeamRelativeTimeElement extends HTMLElement {
    /** @default false */
    withUtcPopover?: boolean;
    /**
     * The date from which to calculate time from. If not set, the current date and time will be used. When passing a string, it's strongly recommended to use the ISO 8601 format to ensure timezones are handled correctly. To convert a date to this format in JavaScript, use [`date.toISOString()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Date/toISOString).
     * @default new Date()
     */
    date?: Date | string;
    /** The formatting style to use. @default 'long' */
    format?: 'long' | 'short' | 'narrow';
    /**
     * When `auto`, values such as "yesterday" and "tomorrow" will be shown when possible. When `always`, values such as "1 day ago" and "in 1 day" will be shown.
     * @default 'auto'
     */
    numeric?: 'always' | 'auto';
    /** Keep the displayed value up to date as time passes. @default false */
    sync?: boolean;
  }

  /**
   * @slot (default) - The content to show inside the scroller.
   * @csspart content - The container that wraps the slotted content.
   * @cssproperty --shadow-color - The base color of the shadow. [default: var(--wa-color-surface-default)]
   * @cssproperty --shadow-size - The size of the shadow. [default: 2rem]
   */
  interface BeamScrollerElement extends HTMLElement {
    content?: HTMLElement;
    /** @default false */
    canScroll?: boolean;
    /** The scroller's orientation. @default 'horizontal' */
    orientation?: 'horizontal' | 'vertical';
    /** Removes the visible scrollbar. @default false */
    withoutScrollbar?: boolean;
    /** Removes the shadows. @default false */
    withoutShadow?: boolean;
  }

  /**
   * @slot (default) - One or more elements to watch for resizing.
   * @event wa-resize - Emitted when the element is resized. (React: `onWaResize`)
   */
  interface BeamResizeObserverElement extends HTMLElement {
    /** Disables the observer. @default false */
    disabled?: boolean;
  }

  /**
   * @csspart indicator - The skeleton's indicator which is responsible for its color and animation.
   * @cssproperty --color - The color of the skeleton.
   * @cssproperty --sheen-color - The sheen color when the skeleton is in its loading state.
   */
  interface BeamSkeletonElement extends HTMLElement {
    /** Determines which effect the skeleton will use. @default 'none' */
    effect?: 'pulse' | 'sheen' | 'none';
  }

  /**
   * @slot label - The slider label. Alternatively, you can use the `label` attribute.
   * @slot hint - Text that describes how to use the input. Alternatively, you can use the `hint` attribute. instead.
   * @slot reference - One or more reference labels to show visually below the slider.
   * @csspart label - The element that contains the sliders's label.
   * @csspart hint - The element that contains the slider's description.
   * @csspart slider - The focusable element with `role="slider"`. Contains the track and reference slot.
   * @csspart track - The slider's track.
   * @csspart indicator - The colored indicator that shows from the start of the slider to the current value.
   * @csspart markers - The container that holds all the markers when `with-markers` is used.
   * @csspart marker - The individual markers that are shown when `with-markers` is used.
   * @csspart references - The container that holds references that get slotted in.
   * @csspart thumb - The slider's thumb.
   * @csspart thumb-min - The min value thumb in a range slider.
   * @csspart thumb-max - The max value thumb in a range slider.
   * @csspart tooltip - The tooltip, a `<wa-tooltip>` element.
   * @csspart tooltip__tooltip - The tooltip's `tooltip` part.
   * @csspart tooltip__content - The tooltip's `content` part.
   * @csspart tooltip__arrow - The tooltip's `arrow` part.
   * @cssproperty --track-size - The height or width of the slider's track. [default: 0.75em]
   * @cssproperty --marker-width - The width of each individual marker. [default: 0.1875em]
   * @cssproperty --marker-height - The height of each individual marker. [default: 0.1875em]
   * @cssproperty --thumb-width - The width of the thumb. [default: 1.25em]
   * @cssproperty --thumb-height - The height of the thumb. [default: 1.25em]
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamSliderElement extends HTMLElement {
    /** Override validation target to point to the focusable element */
    validationTarget?: undefined | HTMLElement;
    slider?: HTMLElement;
    thumb?: HTMLElement;
    thumbMin?: HTMLElement;
    thumbMax?: HTMLElement;
    track?: HTMLElement;
    tooltip?: unknown;
    /**
     * The slider's label. If you need to provide HTML in the label, use the `label` slot instead.
     * @default ''
     */
    label?: string;
    /** The slider hint. If you need to display HTML, use the hint slot instead. @default '' */
    hint?: string;
    /** The name of the slider. This will be submitted with the form as a name/value pair. @default null */
    name?: string | null;
    /** The minimum value of a range selection. Used only when range attribute is set. @default 0 */
    minValue?: number;
    /** The maximum value of a range selection. Used only when range attribute is set. @default 50 */
    maxValue?: number;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: number;
    /** The current value of the slider, submitted as a name/value pair with form data. */
    value?: number;
    /** Converts the slider to a range slider with two thumbs. @default false */
    range?: boolean;
    /** Get if this is a range slider */
    isRange?: boolean;
    /** Disables the slider. @default false */
    disabled?: boolean;
    /** Makes the slider a read-only field. @default false */
    readonly?: boolean;
    /** The orientation of the slider. @default 'horizontal' */
    orientation?: 'horizontal' | 'vertical';
    /** The slider's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** The starting value from which to draw the slider's fill, which is based on its current value. */
    indicatorOffset?: number;
    /** The minimum value allowed. @default 0 */
    min?: number;
    /** The maximum value allowed. @default 100 */
    max?: number;
    /** The granularity the value must adhere to when incrementing and decrementing. @default 1 */
    step?: number;
    /** The distance of the tooltip from the slider's thumb. @default 8 */
    tooltipDistance?: number;
    /** The placement of the tooltip in reference to the slider's thumb. @default 'top' */
    tooltipPlacement?: 'top' | 'right' | 'bottom' | 'left';
    /** Draws markers at each step along the slider. @default false */
    withMarkers?: boolean;
    /** Draws a tooltip above the thumb when the control has focus or is dragged. @default false */
    withTooltip?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /**
     * A custom formatting function to apply to the value. This will be shown in the tooltip and announced by screen readers. Must be set with JavaScript. Property only.
     */
    valueFormatter?: unknown;
    /** @default false */
    required?: boolean;
    input?: unknown;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
  }

  /**
   * @slot (default) - The switch's label.
   * @slot hint - Text that describes how to use the switch. Alternatively, you can use the `hint` attribute.
   * @csspart base - The component's base wrapper.
   * @csspart control - The control that houses the switch's thumb.
   * @csspart thumb - The switch's thumb.
   * @csspart label - The switch's label.
   * @csspart hint - The hint's wrapper.
   * @cssproperty --width - The width of the switch.
   * @cssproperty --height - The height of the switch.
   * @cssproperty --thumb-size - The size of the thumb.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamSwitchElement extends HTMLElement {
    input?: unknown;
    /** The name of the switch, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** The value of the switch, submitted as a name/value pair with form data. */
    value?: string | null;
    /** The switch's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** Disables the switch. @default false */
    disabled?: boolean;
    /** Draws the checkbox in a checked state. */
    checked?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultChecked?: boolean;
    /** Makes the switch a required field. @default false */
    required?: boolean;
    /** The switch's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The tab's label.
   * @csspart remove-button - The remove button.
   * @csspart base - The component's base wrapper.
   * @cssproperty --beam-tab-remove-size - Width/height of the remove button. [default: 1rem]
   * @cssproperty --beam-tab-remove-color - Remove button color. Defaults to the inherited tab color at reduced opacity.
   * @event wa-remove - Emitted when the remove button is activated. Composed, so it crosses shadow boundaries (extensions render inside a shadow root).
   */
  interface BeamTabElement extends HTMLElement {
    /** @default false */
    withRemove?: boolean;
    tab?: HTMLElement;
    /**
     * The name of the tab panel this tab is associated with. The panel must be located in the same tab group.
     * @default ''
     */
    panel?: string;
    /** Disables the tab and prevents selection. @default false */
    disabled?: boolean;
  }

  /**
   * @slot start - Content to place in the start panel.
   * @slot end - Content to place in the end panel.
   * @slot divider - The divider. Useful for slotting in a custom icon that renders as a handle.
   * @csspart start - The start panel.
   * @csspart end - The end panel.
   * @csspart panel - Targets both the start and end panels.
   * @csspart divider - The divider that separates the start and end panels.
   * @cssproperty --divider-width - The width of the visible divider. [default: 4px]
   * @cssproperty --divider-hit-area - The invisible region around the divider where dragging can occur. This is usually wider than the divider to facilitate easier dragging. [default: 12px]
   * @cssproperty --min - The minimum allowed size of the primary panel. [default: 0]
   * @cssproperty --max - The maximum allowed size of the primary panel. [default: 100%]
   * @event wa-reposition - Emitted when the divider's position changes. (React: `onWaReposition`)
   */
  interface BeamSplitPanelElement extends HTMLElement {
    divider?: HTMLElement;
    /**
     * The current position of the divider from the primary panel's edge as a percentage 0-100. Defaults to 50% of the container's initial size.
     * @default 50
     */
    position?: number;
    /** The current position of the divider from the primary panel's edge in pixels. */
    positionInPixels?: number;
    /** Sets the split panel's orientation. @default 'horizontal' */
    orientation?: 'horizontal' | 'vertical';
    /**
     * Disables resizing. Note that the position may still change as a result of resizing the host element.
     * @default false
     */
    disabled?: boolean;
    /**
     * If no primary panel is designated, both panels will resize proportionally when the host element is resized. If a primary panel is designated, it will maintain its size and the other panel will grow or shrink as needed when the host element is resized.
     */
    primary?: 'start' | 'end' | undefined;
    /**
     * One or more space-separated values at which the divider should snap. Values can be in pixels or percentages, e.g. `"100px 50%"`.
     */
    snap?: string | undefined;
    /** How close the divider must be to a snap point until snapping occurs. @default 12 */
    snapThreshold?: number;
  }

  /**
   * @slot (default) - The tab panel's content.
   * @csspart base - The component's base wrapper.
   * @cssproperty --padding - The tab panel's padding.
   */
  interface BeamTabPanelElement extends HTMLElement {
    /** The tab panel's name. @default '' */
    name?: string;
    /** When true, the tab panel will be shown. @default false */
    active?: boolean;
  }

  /**
   * @slot (default) - Used for grouping tab panels in the tab group. Must be `<wa-tab-panel>` elements.
   * @slot nav - Used for grouping tabs in the tab group. Must be `<wa-tab>` elements. Note that `<wa-tab>` will set this slot on itself automatically.
   * @csspart base - The component's base wrapper.
   * @csspart nav - The tab group's navigation container where tabs are slotted in.
   * @csspart tabs - The container that wraps the tabs.
   * @csspart body - The tab group's body where tab panels are slotted in.
   * @csspart scroll-button - The previous/next scroll buttons that show when tabs are scrollable, a `<wa-button>`.
   * @csspart scroll-button-start - The starting scroll button.
   * @csspart scroll-button-end - The ending scroll button.
   * @csspart scroll-button__base - The scroll button's exported `base` part.
   * @cssproperty --indicator-color - The color of the active tab indicator.
   * @cssproperty --track-color - The color of the indicator's track (the line that separates tabs from panels).
   * @cssproperty --track-width - The width of the indicator's track (the line that separates tabs from panels).
   * @event wa-tab-show - Emitted when a tab is shown. (React: `onWaTabShow`)
   * @event wa-tab-hide - Emitted when a tab is hidden. (React: `onWaTabHide`)
   */
  interface BeamTabGroupElement extends HTMLElement {
    tabGroup?: HTMLElement;
    /** Default slot for `<wa-tab-panel>` children (inside the `body` part container). */
    defaultSlot?: unknown;
    nav?: HTMLElement;
    /** Sets the active tab. @default '' */
    active?: string;
    /** The placement of the tabs. @default 'top' */
    placement?: 'top' | 'bottom' | 'start' | 'end';
    /**
     * When set to auto, navigating tabs with the arrow keys will instantly show the corresponding tab panel. When set to manual, the tab will receive focus but will not show until the user presses spacebar or enter.
     * @default 'auto'
     */
    activation?: 'auto' | 'manual';
    /** Disables the scroll arrows that appear when tabs overflow. @default false */
    withoutScrollControls?: boolean;
  }

  /**
   * @slot label - The textarea's label. Alternatively, you can use the `label` attribute.
   * @slot hint - Text that describes how to use the input. Alternatively, you can use the `hint` attribute.
   * @csspart label - The label
   * @csspart form-control-input - The input's wrapper.
   * @csspart hint - The hint's wrapper.
   * @csspart textarea - The internal `<textarea>` control.
   * @csspart base - The wrapper around the `<textarea>` control.
   * @csspart count - The character count element, rendered when the `with-count` attribute is present.
   * @event wa-invalid - Emitted when the form control has been checked for validity and its constraints aren't satisfied. (React: `onWaInvalid`)
   */
  interface BeamTextareaElement extends HTMLElement {
    input?: unknown;
    base?: HTMLDivElement;
    sizeAdjuster?: HTMLTextAreaElement;
    /** The name of the textarea, submitted as a name/value pair with form data. @default null */
    name?: string | null;
    /** The current value of the input, submitted as a name/value pair with form data. */
    value?: unknown;
    /** The default value of the form control. Primarily used for resetting the form control. */
    defaultValue?: string;
    /** The textarea's size. @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /** The textarea's visual appearance. @default 'outlined' */
    appearance?: 'filled' | 'outlined' | 'filled-outlined';
    /** The textarea's label. If you need to display HTML, use the `label` slot instead. @default '' */
    label?: string;
    /** The textarea's hint. If you need to display HTML, use the `hint` slot instead. @default '' */
    hint?: string;
    /** Placeholder text to show as a hint when the input is empty. @default '' */
    placeholder?: string;
    /** The number of rows to display by default. @default 4 */
    rows?: number;
    /** Controls how the textarea can be resized. @default 'vertical' */
    resize?: 'none' | 'vertical' | 'horizontal' | 'both' | 'auto';
    /** Disables the textarea. @default false */
    disabled?: boolean;
    /** Makes the textarea readonly. @default false */
    readonly?: boolean;
    /** Makes the textarea a required field. @default false */
    required?: boolean;
    /** The minimum length of input that will be considered valid. */
    minlength?: number;
    /** The maximum length of input that will be considered valid. */
    maxlength?: number;
    /**
     * Specifies what permission the browser has to provide assistance in filling out form field values. Refer to [this page on MDN](https://developer.mozilla.org/en-US/docs/Web/HTML/Attributes/autocomplete) for available values.
     */
    autocomplete?: string;
    /** Used to customize the label or icon of the Enter key on virtual keyboards. */
    enterkeyhint?: 'enter' | 'done' | 'go' | 'next' | 'previous' | 'search' | 'send';
    /**
     * Tells the browser what type of data will be entered by the user, allowing it to display the appropriate virtual keyboard on supportive devices.
     */
    inputmode?: 'none' | 'text' | 'decimal' | 'numeric' | 'tel' | 'search' | 'email' | 'url';
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `label` element so the server-rendered markup includes the label before the component hydrates on the client.
     * @default false
     */
    withLabel?: boolean;
    /**
     * Only required for SSR. Set to `true` if you're slotting in a `hint` element so the server-rendered markup includes the hint before the component hydrates on the client.
     * @default false
     */
    withHint?: boolean;
    /**
     * Shows a character count below the textarea. When `maxlength` is set, shows remaining characters instead.
     * @default false
     */
    withCount?: boolean;
    /** @default null */
    customError?: string | null;
    labels?: unknown;
    /**
     * By default, form controls are associated with the nearest containing `<form>` element. This attribute allows you to place the form control outside of a form and associate it with the form that has this `id`. The form must be in the same document or shadow root for this to work.
     */
    form?: HTMLFormElement | null;
    validity?: unknown;
    willValidate?: unknown;
    validationMessage?: unknown;
    /** Override this to change where constraint validation popups are anchored. */
    validationTarget?: undefined | HTMLElement;
  }

  /**
   * @slot (default) - The default slot.
   * @slot expand-icon - The icon to show when the tree item is expanded. Works best with `<wa-icon>`.
   * @slot collapse-icon - The icon to show when the tree item is collapsed. Works best with `<wa-icon>`.
   * @csspart base - The component's base wrapper.
   * @cssproperty --indent-size - The size of the indentation for nested items. [default: var(--wa-space-m)]
   * @cssproperty --indent-guide-color - The color of the indentation line. [default: var(--wa-color-surface-border)]
   * @cssproperty --indent-guide-offset - The amount of vertical spacing to leave between the top and bottom of the indentation line's starting position. [default: 0]
   * @cssproperty --indent-guide-style - The style of the indentation line, e.g. solid, dotted, dashed. [default: solid]
   * @cssproperty --indent-guide-width - The width of the indentation line. [default: 0]
   * @event wa-selection-change - Emitted when a tree item is selected or deselected. (React: `onWaSelectionChange`)
   */
  interface BeamTreeElement extends HTMLElement {
    defaultSlot?: unknown;
    expandedIconSlot?: unknown;
    collapsedIconSlot?: unknown;
    /**
     * The selection behavior of the tree. Single selection allows only one node to be selected at a time. Multiple displays checkboxes and allows more than one node to be selected. Leaf allows only leaf nodes to be selected.
     * @default 'single'
     */
    selection?: 'single' | 'multiple' | 'leaf';
  }

  interface BeamMarkdownElement extends HTMLElement {
    /**
     * The tab stop width used when converting leading tabs to spaces during whitespace normalization.
     * @default 4
     */
    tabSize?: number;
    /** A reference to the shared Marked instance for convenience. Equivalent to `WaMarkdown.getMarked()`. */
    marked?: unknown;
  }

  /**
   * @slot (default) - The page's main content.
   * @slot banner - The banner that gets display above the header. The banner will not be shown if no content is provided.
   * @slot header - The header to display at the top of the page. If a banner is present, the header will appear below the banner. The header will not be shown if there is no content.
   * @slot subheader - A subheader to display below the `header`. This is a good place to put things like breadcrumbs.
   * @slot menu - The left side of the page. If you slot an element in here, you will override the default `navigation` slot and will be handling navigation on your own. This also will not disable the fallback behavior of the navigation button. This section "sticks" to the top as the page scrolls.
   * @slot navigation-header - The header for a navigation area. On mobile this will be the header for `<wa-drawer>`.
   * @slot navigation - The main content to display in the navigation area. This is displayed on the left side of the page, if `menu` is not used. This section "sticks" to the top as the page scrolls.
   * @slot navigation-footer - The footer for a navigation area. On mobile this will be the footer for `<wa-drawer>`.
   * @slot navigation-toggle - Use this slot to slot in your own button + icon for toggling the navigation drawer. By default it is a `<wa-button>` + a 3 bars `<wa-icon>`
   * @slot navigation-toggle-icon - Use this to slot in your own icon for toggling the navigation drawer. By default it is 3 bars `<wa-icon>`.
   * @slot main-header - Header to display inline above the main content.
   * @slot main-footer - Footer to display inline below the main content.
   * @slot aside - Content to be shown on the right side of the page. Typically contains a table of contents, ads, etc. This section "sticks" to the top as the page scrolls.
   * @slot skip-to-content - The "skip to content" slot. You can override this If you would like to override the `Skip to content` button and add additional "Skip to X", they can be inserted here.
   * @slot footer - The content to display in the footer. This is always displayed underneath the viewport so will always make the page "scrollable".
   * @csspart base - The component's base wrapper.
   * @csspart banner - The banner to show above header.
   * @csspart header - The header, usually for top level navigation / branding.
   * @csspart subheader - Shown below the header, usually intended for things like breadcrumbs and other page level navigation.
   * @csspart body - The wrapper around menu, main, and aside.
   * @csspart menu - The left hand side of the page. Generally intended for navigation.
   * @csspart navigation - The `<nav>` that wraps the navigation slots on desktop viewports.
   * @csspart navigation-header - The header for a navigation area. On mobile this will be the header for `<wa-drawer>`.
   * @csspart navigation-footer - The footer for a navigation area. On mobile this will be the footer for `<wa-drawer>`.
   * @csspart navigation-toggle - The default `<wa-button>` that will toggle the `<wa-drawer>` for mobile viewports.
   * @csspart navigation-toggle-icon - The default `<wa-icon>` displayed inside of the navigation-toggle button.
   * @csspart main-header - The header above main content.
   * @csspart main-content - The main content.
   * @csspart main-footer - The footer below main content.
   * @csspart aside - The right hand side of the page. Used for things like table of contents, ads, etc.
   * @csspart skip-links - Wrapper around skip-link
   * @csspart skip-link - The "skip to main content" link
   * @csspart footer - The footer of the page. This is always below the initial viewport size.
   * @csspart dialog-wrapper - A wrapper around elements such as dialogs or other modal-like elements.
   * @cssproperty --menu-width - The width of the page's "menu" section. [default: auto]
   * @cssproperty --main-width - The width of the page's "main" section. [default: 1fr]
   * @cssproperty --aside-width - The wide of the page's "aside" section. [default: auto]
   * @cssproperty --banner-height - The height of the banner. This gets calculated when the page initializes. If the height is known, you can set it here to prevent shifting when the page loads. [default: 0px]
   * @cssproperty --header-height - The height of the header. This gets calculated when the page initializes. If the height is known, you can set it here to prevent shifting when the page loads. [default: 0px]
   * @cssproperty --subheader-height - The height of the subheader. This gets calculated when the page initializes. If the height is known, you can set it here to prevent shifting when the page loads. [default: 0px]
   */
  interface BeamPageElement extends HTMLElement {
    header?: HTMLElement;
    menu?: HTMLElement;
    main?: HTMLElement;
    aside?: HTMLElement;
    subheader?: HTMLElement;
    footer?: HTMLElement;
    banner?: HTMLElement;
    navigationDrawer?: unknown;
    navigationToggleSlot?: unknown;
    /**
     * The view is a reflection of the "mobileBreakpoint", when the page is larger than the `mobile-breakpoint` (768px by default), it is considered to be a "desktop" view. The view is merely a way to distinguish when to show/hide the navigation. You can use additional media queries to make other adjustments to content as necessary. The default is "desktop" because the "mobile navigation drawer" isn't accessible via SSR due to drawer requiring JS.
     * @default 'desktop'
     */
    view?: 'mobile' | 'desktop';
    /**
     * Whether or not the navigation drawer is open. Note, the navigation drawer is only "open" on mobile views.
     * @default false
     */
    navOpen?: boolean;
    /**
     * At what page width to hide the "navigation" slot and collapse into a hamburger button. Accepts both numbers (interpreted as px) and CSS lengths (e.g. `50em`), which are resolved based on the root element.
     * @default '768px'
     */
    mobileBreakpoint?: string;
    /** Where to place the navigation when in the mobile viewport. @default 'start' */
    navigationPlacement?: 'start' | 'end';
    /**
     * Determines whether or not to hide the default hamburger button. This will automatically flip to "true" if you add an element with `data-toggle-nav` anywhere in the element light DOM. Generally this will be set for you and you don't need to do anything, unless you're using SSR, in which case you should set this manually for initial page loads.
     * @default false
     */
    disableNavigationToggle?: boolean;
    pageResizeObserver?: unknown;
    updateAsideAndMenuHeights?: unknown;
  }

  /**
   * @cssproperty --wa-panel-border-radius - Outer corner radius of the table block. [default: 0.75rem]
   * @cssproperty --wa-color-surface-raised - Background when the `card` attribute is set.
   * @cssproperty --wa-color-surface-border - Border color of the card variant and row separators.
   * @cssproperty --wa-color-text-normal - Primary text color.
   * @cssproperty --wa-color-text-quiet - Header label and secondary text color.
   * @cssproperty --wa-font-size-s - Body cell font size. [default: 0.875rem]
   * @cssproperty --wa-font-size-xs - Header label font size. [default: 0.75rem]
   * @cssproperty --wa-shadow-s - Drop shadow for the card variant.
   * @cssproperty --cell-padding-y - Vertical padding for header, body, and title-bar cells. Default is the "compact" density that every dashboard mockup in this codebase reaches for. Use the `density` attribute below for the named presets; this variable is for fine-grained overrides. [default: 0.5rem]
   * @cssproperty --cell-padding-x - Horizontal padding for header, body, and title-bar cells. [default: 1rem]
   * @cssproperty --beam-table-min-width - Narrowest the table gets before it scrolls sideways. With fixed layout, columns without a width share what the fixed ones leave, and shrink to nothing on a narrow page; set this on tables with many fixed columns. [default: 0]
   */
  interface BeamTableElement extends HTMLElement {
    /** @default [] */
    columns?: unknown;
    /** @default [] */
    data?: any[];
    groupBy?: string | undefined;
    /**
     * Group keys to pin to the top of the table, in the given order. Any group not listed here falls through to the default alphabetical sort. A pinned key with no matching rows still renders its (empty) group header, so a table offering `onGroupAction` keeps that affordance for every pinned group — including the ones the user hasn't put anything in yet.
     */
    groupOrder?: string[] | undefined;
    pageSize?: number | undefined;
    pageSizeOptions?: number[] | undefined;
    /** @default 'No data' */
    emptyMessage?: string;
    /** @default false */
    loading?: boolean;
    /** @default 'Loading...' */
    loadingMessage?: string;
    defaultSort?: unknown;
    /** @default false */
    defaultCollapsed?: boolean;
    minGroupSize?: number;
    tableTitle?: string | undefined;
    /**
     * Cell density preset — `compact` (default, 0.5rem vertical) or `comfortable` (0.75rem vertical). Setting `--cell-padding-y` / `--cell-padding-x` inline overrides this.
     * @default 'compact'
     */
    density?: 'compact' | 'comfortable';
    /**
     * Slots for an external owner (e.g. the React wrapper) to portal content into. When set, the table emits a placeholder with `data-beam-portal-id` — `__top-row__` for the top row, `__group-header__:{groupKey}` for each group's header — and the owner is expected to mount its own DOM there. If unset, the table renders its built-in defaults.
     * @default false
     */
    hasTopRow?: boolean;
    /** @default false */
    hasGroupHeader?: boolean;
    /**
     * When set, each data row is clickable to expand an inline detail region rendered beneath it. The table prepends a chevron column, tracks expansion state internally, emits a `beam-row-expand` event on toggle, and emits a `__row-detail__:{rowKey}` portal placeholder for the expanded row so an external owner (the React wrapper) can mount the detail content.
     * @default false
     */
    hasRowDetail?: boolean;
    onGroupAction?: unknown;
    rowKey?: unknown;
    /**
     * Row-detail placeholders emitted in the last render. Consumed by the React wrapper to portal detail content into the matching `__row-detail__` cell.
     */
    renderedDetailKeys?: unknown;
    /**
     * The groups currently rendered (post-pagination). Exposed so external owners (e.g. the React wrapper) can resolve a `__group-header__:{key}` placeholder back to its full `BeamTableGroup` (key + rows + totalRows) when portaling content into it.
     */
    renderedGroups?: unknown;
  }

  /**
   * @cssproperty --beam-json-max-height - Maximum height of the code block before scrolling kicks in. [default: 60vh]
   * @cssproperty --wa-color-text-normal - Primary text color.
   * @cssproperty --wa-color-text-quiet - Toolbar label color.
   * @cssproperty --wa-color-surface-default - Code block background.
   * @cssproperty --wa-color-surface-border - Toolbar separator color.
   * @cssproperty --wa-border-radius-m - Outer corner radius.
   */
  interface BeamJsonElement extends HTMLElement {
    /** @default undefined */
    data?: any;
    /** @default '' */
    label?: string;
    /** @default 2 */
    indent?: number;
    /** @default false */
    noToolbar?: boolean;
    /** @default false */
    showPath?: boolean;
  }

  /**
   * @slot (default) - Free-form content rendered between the title block and the actions slot. Useful for breadcrumbs, secondary metadata, or filters that should sit under the title.
   * @slot actions - Right-aligned action elements (typically `<beam-button>`s).
   * @csspart base - The component's outer flex wrapper.
   * @csspart text - The text block (title + description + default slot).
   * @csspart title - The H1 title element.
   * @csspart description - The description paragraph element.
   * @csspart actions - Container wrapping the `actions` slot.
   * @cssproperty --beam-page-header-title-size - Title font size. Default `1.25rem` (20px) matches the mockups every news-agent extension was rolling by hand. [default: 1.25rem]
   * @cssproperty --beam-page-header-spacing - Bottom margin reserved below the header. Defaults to `0` so the header composes naturally inside a flex/grid parent that already has `gap`. Set to `1.5rem` explicitly when used inside a legacy block-layout page. [default: 0]
   * @cssproperty --beam-page-header-gap - Gap between the text block and the actions slot. [default: 1rem]
   */
  interface BeamPageHeaderElement extends HTMLElement {
    /** Page title. Rendered as an H1. @default '' */
    label?: string;
    /** Optional description rendered below the title. @default '' */
    description?: string;
  }

  /**
   * @slot (default) - Free-form content rendered between the message and the footer (custom form fields, secondary text).
   * @slot footer - Replaces the default Cancel/Confirm button row entirely. Use when you need bespoke buttons.
   * @csspart base - The fixed-position overlay backdrop.
   * @csspart panel - The dialog panel.
   * @csspart title - The H2 title element.
   * @csspart message - The message paragraph element.
   * @csspart footer - The footer container holding the cancel/confirm buttons.
   * @csspart cancel-button - The cancel button.
   * @csspart confirm-button - The confirm button.
   * @cssproperty --beam-confirm-dialog-width - Maximum panel width. [default: 28rem]
   * @cssproperty --beam-confirm-dialog-radius - Panel corner radius. [default: 0.75rem]
   * @cssproperty --beam-confirm-dialog-z-index - Stacking context for the overlay. [default: 50]
   * @event wa-show - Fired when the dialog opens.
   * @event wa-hide - Fired when the dialog closes for any reason.
   * @event wa-cancel - Fired when the dialog is dismissed via the cancel button, overlay click, Escape, or `cancel()`. Bubbles, composed.
   * @event wa-confirm - Fired when the user clicks the confirm button. Bubbles, composed.
   */
  interface BeamConfirmDialogElement extends HTMLElement {
    /** When true, the dialog is shown. Toggle from the consumer to open/close. @default false */
    open?: boolean;
    /** Title shown at the top of the dialog. @default 'Confirm' */
    label?: string;
    /** Body text rendered under the title. @default '' */
    message?: string;
    /** Confirm button label. @default 'Confirm' */
    confirmLabel?: string;
    /** Cancel button label. @default 'Cancel' */
    cancelLabel?: string;
    /** Visual variant of the confirm button. @default 'brand' */
    confirmVariant?: unknown;
  }

  /**
   * @csspart base - The component's outer wrapper.
   * @csspart info - The "Showing X–Y of Z" info block.
   * @csspart controls - The right-side controls block (page input + prev/next).
   * @csspart prev-button - The previous-page button.
   * @csspart next-button - The next-page button.
   * @csspart page-input - The page-number text input.
   * @csspart page-size-select - The page-size dropdown.
   * @cssproperty --beam-pagination-color - Color of the surrounding text. [default: var(--wa-color-text-quiet)]
   * @cssproperty --beam-pagination-active-color - Color of the page-number / button text on hover. [default: var(--wa-color-text-normal)]
   * @cssproperty --beam-pagination-border-color - Border color of buttons and inputs. [default: var(--wa-color-surface-border)]
   * @event wa-page-change - Fired when the user clicks Prev/Next, edits the page input, or any other navigation control. Bubbles, composed.
   * @event wa-page-size-change - Fired when the user picks a new page size from the dropdown. Bubbles, composed. The page is NOT auto-reset; consumers should clamp the page when responding.
   */
  interface BeamPaginationElement extends HTMLElement {
    /** 1-indexed current page number. @default 1 */
    page?: number;
    /** Items per page. @default 10 */
    pageSize?: number;
    /** Total number of items across all pages. @default 0 */
    total?: number;
    /**
     * Optional comma-separated list of page-size choices, e.g. "10,25,50,100". When set, a `<select>` dropdown is rendered to the left of the info text.
     * @default ''
     */
    pageSizeOptions?: string;
    /** Hide the "Showing X–Y of Z" info block. @default false */
    hideInfo?: boolean;
    /** Hide the page input (Prev/Next only). @default false */
    hidePageInput?: boolean;
    /** Total number of pages, clamped to at least 1. */
    totalPages?: number;
    /** First (1-indexed) item shown on the current page. Returns 0 when total is 0. */
    rangeStart?: number;
    /** Last (1-indexed) item shown on the current page. */
    rangeEnd?: number;
  }

  /**
   * @slot (default) - The toast body content. Replaces the `message` attribute when used.
   * @slot icon - Optional icon to render at the start of the toast.
   * @slot action - Optional inline action element (e.g. a `beam-button`) that replaces the auto-generated action button.
   * @csspart base - The card outer element.
   * @csspart icon - The icon slot wrapper.
   * @csspart message - The message body element.
   * @csspart action - The action slot wrapper.
   * @csspart close-button - The dismiss button.
   * @cssproperty --beam-toast-min-width - Minimum width of the toast card. [default: 18rem]
   * @cssproperty --beam-toast-max-width - Maximum width of the toast card. [default: 24rem]
   * @cssproperty --beam-toast-radius - Card corner radius. [default: 0.5rem]
   * @event wa-show - Fired after the toast is mounted and visible.
   * @event wa-hide - Fired when the toast dismisses for any reason. Bubbles, composed.
   * @event wa-action - Fired when the user clicks the action button (when one is provided). Bubbles, composed.
   */
  interface BeamToastElement extends HTMLElement {
    /** Visual variant. @default 'info' */
    variant?: unknown;
    /** Plain-text message. Replaced by default-slot content when present. @default '' */
    message?: string;
    /** Auto-dismiss after N ms. 0 = sticky. @default 0 */
    duration?: number;
    /** Identifier supplied by the host stack. @default 0 */
    toastId?: number;
    /** Optional action label rendered as a default action button. @default '' */
    actionLabel?: string;
    /** Hide the close button. @default false */
    noClose?: boolean;
    /** Wide layout for detailed content. @default false */
    wide?: boolean;
    /** Secondary detail text below the message. @default '' */
    details?: string;
    /** Show a drain progress bar that empties over `duration`. @default false */
    showProgress?: boolean;
  }

  /**
   * @csspart base - The fixed-position container.
   * @cssproperty --beam-toast-stack-gap - Vertical gap between toasts. [default: 0.5rem]
   * @cssproperty --beam-toast-stack-offset - Distance from the screen edge. [default: 1rem]
   * @cssproperty --beam-toast-stack-z-index - Stacking context. [default: 70]
   * @event wa-show - Fired when a new toast is appended. Bubbles, composed.
   * @event wa-hide - Fired when a toast is removed. Bubbles, composed.
   */
  interface BeamToastStackElement extends HTMLElement {
    /** Where toasts appear on the screen. @default 'bottom-end' */
    placement?: 'top-start' | 'top-end' | 'top-center' | 'bottom-start' | 'bottom-end' | 'bottom-center';
    /** Maximum number of toasts visible at once. Older toasts beyond this limit are dropped. @default 5 */
    maxToasts?: number;
    /** Get the active toasts as a frozen array (test/debug helper). */
    toasts?: unknown;
  }

  /**
   * @csspart base - The component's outer wrapper.
   * @csspart header - The header bar (language label + copy button).
   * @csspart lang - The language label inside the header.
   * @csspart copy-button - The copy button.
   * @csspart body - The scrollable code area that holds the Shiki output.
   * @cssproperty --beam-code-snippet-bg - Background of the code area. Defaults to the sidebar color in dark mode and the surface-hover color in light mode.
   * @cssproperty --beam-code-snippet-radius - Outer border radius. [default: 0.5rem]
   */
  interface BeamCodeSnippetElement extends HTMLElement {
    /** Source code to render. @default '' */
    code?: string;
  }

  /**
   * @csspart bar - The fixed-position sticky bar at the bottom of the viewport.
   * @csspart bar-content - The max-width container inside the bar.
   * @csspart summary - The summary text and pulsing indicator block.
   * @csspart indicator - The pulsing colored dot.
   * @csspart actions - The right-side actions cluster (discard / review / save).
   * @csspart discard-button - The discard button.
   * @csspart review-button - The review button.
   * @csspart save-button - The primary save button rendered in the bar.
   * @csspart dialog - The dialog overlay backdrop.
   * @csspart dialog-panel - The dialog panel.
   * @csspart dialog-header - The dialog header row (title + summary count).
   * @csspart dialog-body - The scrollable dialog body containing the three change sections.
   * @csspart dialog-footer - The dialog footer row (close + save-all).
   * @csspart section - Each modified / added / deleted section wrapper inside the dialog.
   * @csspart entry - Each individual change entry card in the dialog.
   * @cssproperty --beam-change-bar-z-index - Stacking context for the bar. [default: 30]
   * @cssproperty --beam-change-bar-dialog-z-index - Stacking context for the review dialog. [default: 40]
   * @cssproperty --beam-change-bar-bg - Background of the sticky bar. [default: var(--color-beam-sidebar)]
   * @cssproperty --beam-change-bar-border - Top border color of the bar. [default: var(--color-beam-border)]
   * @cssproperty --beam-change-bar-max-width - Max width of the inner bar content. [default: 80rem]
   * @event wa-review-show - Fired when the review dialog opens.
   * @event wa-review-hide - Fired when the review dialog closes for any reason.
   * @event wa-state-change - Fired when the bar transitions between high-level states. Consumers can use this to drive per-field status UI (e.g., spinners, status dots) without polling. Bubbles, composed.
   * @event wa-save - Fired when the user clicks Save (either in the bar or the dialog footer). Also fired automatically when `auto-save` is enabled and the debounce window elapses. Bubbles, composed.
   * @event wa-discard - Fired when the user clicks Discard. Bubbles, composed.
   */
  interface BeamChangeBarElement extends HTMLElement {
    /** The change set to render. Bar is hidden when all three lists are empty. @default {} */
    changes?: unknown;
    /** Validation errors keyed by `entry.key`. When non-empty, Save is disabled. @default [] */
    errors?: unknown;
    /** Show the Save button as "Saving…" and disable it while a save is in flight. @default false */
    saving?: boolean;
    /** Override the auto-derived summary text (e.g. "2 added, 1 modified"). @default '' */
    summaryText?: string;
    /** Label of the Save button. @default 'Save' */
    saveLabel?: string;
    /** Label of the Save button while saving. @default 'Saving...' */
    savingLabel?: string;
    /** Label of the Discard button. @default 'Discard' */
    discardLabel?: string;
    /** Label of the Review button. @default 'Review' */
    reviewLabel?: string;
    /** Title of the review dialog. @default 'Review Changes' */
    reviewTitle?: string;
    /** Hide the Review button + dialog entirely. @default false */
    noReview?: boolean;
    /**
     * Render the bar inline at the host's normal flow position instead of fixed to the bottom of the viewport. Useful for in-page docs/previews and for embedding the bar inside a settings panel.
     * @default false
     */
    inline?: boolean;
    /**
     * Auto-save mode. When enabled, the bar dispatches `wa-save` automatically (debounced by `auto-save-debounce`) whenever `changes` is dirty AND `errors` is empty, and the visible bar UI is hidden. If validation errors appear, the bar falls back to its normal interactive state so the user can fix them. The consumer still owns the actual save logic via the `wa-save` handler — the bar only schedules the dispatch.
     * @default false
     */
    autoSave?: boolean;
    /**
     * Debounce window in milliseconds before auto-save dispatches `wa-save`. Resets every time `changes` updates so rapid edits collapse into one save.
     * @default 800
     */
    autoSaveDebounce?: number;
    /**
     * Public read-only view of the bar's high-level state. Useful for consumers that want to drive per-field UI (spinners, status dots) from the bar's internal phase. Also reflected onto the host as `data-state` for CSS.
     */
    state?: 'idle' | 'pending' | 'saving' | 'paused-errors';
  }

  /**
   * @slot icon - Top-left icon. Pass a `<beam-icon>`, emoji, or any inline-sized element. Falls back to empty if no icon is provided. Shortcut: set the `icon` attribute to a Font Awesome name (e.g. `"bolt"`) and the card renders a softly-tinted `<beam-icon>` for you. Anything in the slot wins over the shortcut.
   * @slot (default) - Default slot rendered below the standard fields. Useful for sparklines or auxiliary content.
   * @csspart base - The card's outer container.
   * @csspart header - Row containing the icon and change indicator.
   * @csspart icon - Wrapper around the icon slot.
   * @csspart change - The delta indicator span.
   * @csspart value - The big value text.
   * @csspart label - The label text.
   * @csspart sub - The subtitle text.
   * @cssproperty --beam-kpi-card-padding - Inner padding of the card. [default: 1rem]
   * @cssproperty --beam-kpi-card-radius - Outer corner radius. [default: 0.5rem]
   * @cssproperty --beam-kpi-card-value-size - Font size of the value. [default: 1.5rem]
   * @cssproperty --beam-kpi-card-background - Card background. Defaults to `var(--wa-color-surface-raised)` so it matches the host's `.card` look.
   * @cssproperty --beam-kpi-card-border-color - Card border color. Defaults to `var(--color-beam-border)`.
   */
  interface BeamKpiCardElement extends HTMLElement {
    /** The big primary value, e.g. "23" or "$306" or "892K". @default '' */
    value?: string;
    /** Short label rendered below the value. @default '' */
    label?: string;
    /** Optional secondary line below the label. @default '' */
    sub?: string;
    /** Delta indicator string, e.g. "+12%" or "-5.2%". Omit to hide. @default '' */
    change?: string;
    /**
     * Coloring for the change text. `positive` → success green, `negative` → error red, `neutral` → muted gray. Defaults to `neutral`.
     * @default 'neutral'
     */
    tone?: 'positive' | 'negative' | 'neutral';
    /**
     * Shortcut for the `icon` slot — set this to a Font Awesome name (e.g. `"bolt"`, `"file-lines"`) and the card renders a softly-tinted `<beam-icon>` for you. Slotted content always wins.
     * @default ''
     */
    icon?: string;
    /** The value is still being computed: a pulsing skeleton replaces it and the change. @default false */
    loading?: boolean;
  }

  /**
   * @slot (default) - The label text. Plain string is typical; rich content works too.
   * @slot action - Right-aligned action element (button, link, etc).
   * @csspart base - The outer flex container.
   * @csspart label - The label text span.
   * @cssproperty --beam-section-label-margin-bottom - Bottom margin reserved below the label. Set to 0 if the label sits inline. [default: 1rem]
   */
  interface BeamSectionLabelElement extends HTMLElement {
    // No public properties defined in CEM.
  }

  /**
   * @slot (default) - The pill label (usually a short string like "Enabled" or "Live").
   * @csspart base - The pill element itself.
   * @cssproperty --beam-status-pill-padding - Inner padding. [default: 0.125rem 0.5rem]
   * @cssproperty --beam-status-pill-radius - Corner radius. [default: 4px]
   * @cssproperty --beam-status-pill-font-size - Font size. [default: 0.6875rem]
   */
  interface BeamStatusPillElement extends HTMLElement {
    /**
     * Color treatment. `neutral` (default) uses the muted text color. `success` / `warning` / `error` / `info` / `accent` use the matching semantic palette.
     * @default 'neutral'
     */
    tone?: 'success' | 'warning' | 'error' | 'info' | 'accent' | 'neutral';
  }

  /**
   * @slot (default) - Anything inline-sized. Overrides the `icon` attribute shortcut.
   * @csspart base - The tile element.
   * @cssproperty --beam-icon-tile-size - Width and height of the tile. [default: 2rem]
   * @cssproperty --beam-icon-tile-radius - Corner radius (50% = circle). [default: 50%]
   * @cssproperty --beam-icon-tile-font-size - Icon font size. [default: 0.875rem]
   */
  interface BeamIconTileElement extends HTMLElement {
    /** Tone — defaults to `neutral` (muted gray surface). @default 'neutral' */
    tone?: 'success' | 'warning' | 'error' | 'info' | 'accent' | 'neutral';
    /** Shape — defaults to `circle`. Use `rounded` for a 6px-radius square. @default 'circle' */
    shape?: 'circle' | 'rounded';
    /** Size — defaults to `medium` (2rem). @default 'medium' */
    size?: 'small' | 'medium' | 'large';
    /**
     * Font Awesome icon-name shortcut. If set and nothing is slotted, renders a `<beam-icon name=...>` inside the tile. Slotted content wins.
     * @default ''
     */
    icon?: string;
  }

  /**
   * @slot (default) - Tile content. Typically `<beam-kpi-card>` children, but any block-level child works.
   * @csspart base - The grid container.
   * @cssproperty --beam-kpi-row-min - Minimum column width before the grid reflows. [default: 11rem]
   * @cssproperty --beam-kpi-row-gap - Gap between tiles. [default: 1rem]
   */
  interface BeamKpiRowElement extends HTMLElement {
    // No public properties defined in CEM.
  }

  /**
   * @slot (default) - `beam-card-tree-item` elements.
   * @cssproperty --beam-card-tree-gap - Vertical space between rows. [default: 0.125rem]
   * @cssproperty --beam-card-tree-indent - Width of the connector gutter each level is indented by. [default: 1.75rem]
   * @cssproperty --beam-card-tree-line-color - Connector line color. [default: var(--color-beam-border)]
   * @event wa-select - Fired when a row is activated. `detail.item` is the activated `beam-card-tree-item`.
   */
  interface BeamCardTreeElement extends HTMLElement {
    // No public properties defined in CEM.
  }

  /**
   * @slot (default) - Row label — the name plus any inline chips/pills.
   * @slot icon - Leading icon (usually a `beam-icon`).
   * @slot details - Optional second line under the label (e.g. a count pill).
   * @slot tooltip - Optional content shown in a bubble above the row on hover.
   * @csspart row - The row.
   * @csspart label - Wrapper around the default slot.
   * @csspart details - Wrapper around the details slot.
   * @csspart action - The trailing action affordance.
   * @csspart tooltip - The hover tooltip bubble.
   * @csspart children - Container holding nested items.
   * @event wa-select
   */
  interface BeamCardTreeItemElement extends HTMLElement {
    /** Trailing action text, e.g. "View Screen". Omit to hide the action. @default '' */
    action?: string;
    /** Action text while the row is hovered/focused. Falls back to `action`. @default '' */
    hoverAction?: string;
    /** Set by the parent — whether this item is a top-level row. @default false */
    root?: boolean;
    /** Set by the parent — whether this item is its parent's first child. @default false */
    first?: boolean;
    /** Set by the parent — whether this item is its parent's last child. @default false */
    last?: boolean;
  }

  /**
   * @slot (default) - Nothing. Content is driven by the `value` property.
   * @csspart base - The bordered field wrapper.
   * @csspart tag - Each committed pill.
   * @csspart input - The inner text input.
   * @cssproperty --beam-tag-input-min-height - Minimum field height. Defaults to `--wa-form-control-height`, so the control matches a `beam-input` sitting beside it.
   * @cssproperty --beam-tag-input-gap - Gap between pills. [default: 0.25rem]
   * @event wa-change - Emitted whenever the list changes, by any means. `detail.value` is the new array. Composed, so it crosses shadow boundaries (extensions render inside a shadow root).
   */
  interface BeamTagInputElement extends HTMLElement {
    /**
     * The committed values. A real array, not a delimited string — see the class comment for why that distinction is the whole point of this component.
     * @default []
     */
    value?: string[];
    /** @default '' */
    placeholder?: string;
    /** @default false */
    disabled?: boolean;
    /** Pill color, passed through to the underlying `beam-tag`. @default 'brand' */
    variant?: 'brand' | 'neutral' | 'success' | 'warning' | 'danger';
  }

  /**
   * @csspart base - The trigger button.
   * @csspart panel - The calendar popover panel.
   * @csspart day - Each selectable day cell.
   * @csspart time-menu - The hour or minute dropdown list.
   * @csspart time-option - Each hour or minute in that list.
   * @cssproperty --beam-date-picker-panel-background - Popover background.
   * @cssproperty --beam-date-picker-cell-size - Width/height of a day cell. [default: 2rem]
   * @event wa-change - Emitted when the value changes. `detail.value` is the new value. Composed, so it crosses shadow boundaries (extensions render inside a shadow root).
   */
  interface BeamDatePickerElement extends HTMLElement {
    /**
     * The selected value: `YYYY-MM-DDTHH:mm`, or `YYYY-MM-DD` when `without-time` is set. Empty string means nothing selected. Same format as a native `datetime-local` / `date` input, so this is a drop-in replacement for one.
     * @default ''
     */
    value?: string;
    /** Text shown on the trigger when there is no value. @default 'Select a date' */
    placeholder?: string;
    /** @default false */
    disabled?: boolean;
    /** Date only — hides the time field and drops the time from the value. @default false */
    withoutTime?: boolean;
    /**
     * First day that can be picked (`YYYY-MM-DD`; a time is ignored). Earlier days are disabled.
     * @default ''
     */
    min?: string;
    /** Last day that can be picked (`YYYY-MM-DD`; a time is ignored). Later days are disabled. @default '' */
    max?: string;
    /**
     * The start of a range this picker ends: highlighted, with the days up to the value shaded.
     * @default ''
     */
    rangeStart?: string;
    /** The end of a range this picker starts: highlighted, with the days from the value shaded. @default '' */
    rangeEnd?: string;
  }

  /**
   * @csspart chart - The chart container.
   * @cssproperty --beam-chart-height - Overall chart height. [default: 280px]
   */
  interface BeamLineChartElement extends HTMLElement {
    /** Rows of data points, e.g. `[{ day: 'Apr 10', sent: 5, opened: 3 }]`. @default [] */
    data?: Array<Record<string, unknown>>;
    /** Series to plot, each pulling `key` out of every row. @default [] */
    series?: unknown;
    /** Row key for the x-axis category. @default 'x' */
    xKey?: string;
  }

  /**
   * @csspart chart - The chart container.
   * @cssproperty --beam-chart-height - Overall chart height. [default: 280px]
   */
  interface BeamBarChartElement extends HTMLElement {
    /** Bars to plot, e.g. `[{ label: 'Sent', value: 120 }]`. @default [] */
    data?: unknown;
    /** Optional per-bar color override; defaults to the theme categorical palette. */
    palette?: string[] | undefined;
    /**
     * Stacked mode: when set, each bar is split into one segment per series, read from the datum's `values`. Leaving it unset keeps the original flat behaviour untouched, so every existing caller is unaffected.
     */
    series?: unknown;
  }

  /**
   * @csspart chart - The chart container.
   * @cssproperty --beam-chart-height - Overall chart height. [default: 280px]
   */
  interface BeamDonutChartElement extends HTMLElement {
    /** Slices to plot, e.g. `[{ label: 'Push', value: 45 }]`. @default [] */
    data?: unknown;
    /** Optional per-slice color override; defaults to the theme categorical palette. */
    palette?: string[] | undefined;
  }

  /**
   * @csspart chart - The chart container.
   * @cssproperty --beam-chart-height - Overall chart height. [default: 280px]
   */
  interface BeamFunnelChartElement extends HTMLElement {
    /** Funnel stages in order, e.g. `[{ label: 'Audience', value: 1000 }, …]`. @default [] */
    data?: unknown;
    /** Optional per-stage color override; defaults to the theme categorical palette. */
    palette?: string[] | undefined;
  }

  /**
   * @csspart chart - The chart container.
   * @cssproperty --beam-chart-height - Overall chart height. [default: 280px]
   */
  interface BeamSankeyChartElement extends HTMLElement {
    /** Nodes, e.g. `[{ name: 'Sent' }, { name: 'Opened' }]`. @default [] */
    nodes?: unknown;
    /** Links, e.g. `[{ source: 'Sent', target: 'Opened', value: 80 }]`. @default [] */
    links?: unknown;
  }
}
